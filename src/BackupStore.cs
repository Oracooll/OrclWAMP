using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using static OrclWAMP.Integrity;

namespace OrclWAMP
{
    [DataContract]
    internal sealed class BackupEntry
    {
        [DataMember] public string Name;
        [DataMember] public string Digest;
        [DataMember] public long Modified;
    }

    [DataContract]
    internal sealed class BackupSnapshot
    {
        [DataMember] public string Source;
        [DataMember] public List<BackupEntry> Files = new List<BackupEntry>();
    }

    internal static class BackupStore
    {
        internal const string Folder = "OrclWAMP-Snapshots";
        const string Ext = ".snapshot.json";
        static readonly Regex NamePattern = new Regex(@"\A\d{8}-\d{9}-[A-F0-9]{64}\.snapshot\.json\z");
        static readonly Regex Hex = new Regex(@"\A[A-F0-9]{64}\z");
        static string Blob(string dir, string hash) => Path.Combine(dir, hash + ".blob");
        static bool Within(string a, string b) => (a.TrimEnd('\\') + "\\").StartsWith(b.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        static void Separate(string a, string b)
        {
            if (Within(a, b) || Within(b, a)) throw new IOException(L("Use separate folders.", "Изберете отделни папки."));
        }
        static string CheckedFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Regex.IsMatch(path, @"\A(?:[A-Za-z]:[\\/]|\\\\[^.\\?][^\\]*\\[^\\]+)"))
                throw new IOException(L("Use an absolute drive or network path.", "Използвайте пълен локален или мрежов път."));
            string full = Path.GetFullPath(path);
            if (!Directory.Exists(full)) throw new DirectoryNotFoundException(full);
            Plain(full);
            return full.Length > Path.GetPathRoot(full).Length ? full.TrimEnd('\\') : full;
        }

        static FileStream Lock(string dir, bool reading = false)
        {
            Plain(dir);
            var file = Path.Combine(dir, "snapshot.lock");
            if (File.Exists(file)) Plain(file);
            if (reading && File.Exists(file)) return File.OpenRead(file);
            return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }

        static BackupSnapshot Read(string path)
        {
            Plain(path);
            string file = Path.GetFileName(path);
            if (!NamePattern.IsMatch(file) || Hash(path) != file.Substring(file.Length - Ext.Length - 64, 64)) throw new InvalidDataException(path);
            var m = Json.Parse<BackupSnapshot>(File.ReadAllText(path));
            if (m?.Files == null || string.IsNullOrEmpty(m.Source) ||
                m.Files.Any(f => f == null || string.IsNullOrEmpty(f.Name) || !Hex.IsMatch(f.Digest ?? ""))) throw new InvalidDataException(path);
            return m;
        }

        internal static string[] List(string dir) =>
            Directory.GetFiles(dir, "*" + Ext).Where(path => NamePattern.IsMatch(Path.GetFileName(path))).OrderByDescending(path => path, StringComparer.Ordinal).ToArray();

        internal static string Capture(string source, string destination, int keep)
        {
            if (keep < 1 || keep > 365) throw new ArgumentOutOfRangeException(nameof(keep));
            source = CheckedFolder(source);
            var dir = Path.Combine(CheckedFolder(destination), Folder);
            Separate(source, dir);
            Directory.CreateDirectory(dir);
            using var guard = Lock(dir);
            var versions = List(dir);
            if (versions.Length > 0 && !Read(versions[0]).Source.Equals(source, StringComparison.OrdinalIgnoreCase))
                throw new IOException(L("Choose a different destination for each source.", "Изберете отделна цел за всеки източник."));
            var snapshot = new BackupSnapshot { Source = source };
            var seen = new HashSet<string>();
            int added = 0;
            string temp = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".part");
            try
            {
                foreach (string path in Walk(source))
                {
                    if (Within(path, dir)) throw new IOException(L("Recursive backup.", "Вложен архив."));
                    using var input = File.OpenRead(path);
                    var digest = Hash(path);
                    if (seen.Add(digest))
                    {
                        var blob = Blob(dir, digest);
                        if (!File.Exists(blob))
                        {
                            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) input.CopyTo(output);
                            if (Hash(temp) != digest) throw new IOException(path);
                            File.Move(temp, blob);
                            added++;
                        }
                        else
                        {
                            Plain(blob);
                            if (Hash(blob) != digest) throw new InvalidDataException(blob);
                        }
                    }
                    snapshot.Files.Add(new BackupEntry { Name = path.Substring(source.TrimEnd('\\').Length + 1),
                        Digest = digest, Modified = File.GetLastWriteTimeUtc(path).Ticks });
                }
                if (snapshot.Files.Count == 0) throw new IOException(L("No files to archive.", "Няма файлове за архивиране."));
                File.WriteAllText(temp, Json.Serialize(snapshot));
                string target = Path.Combine(dir, DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff", System.Globalization.CultureInfo.InvariantCulture) + "-" + Hash(temp) + Ext);
                File.Move(temp, target);
                Read(target);
                // Only prune older snapshots after the new version is published and readable.
                if (versions.Length >= keep)
                {
                    var protectedHashes = new HashSet<string>(seen);
                    var expired = new HashSet<string>();
                    for (int i = 0; i < versions.Length; i++)
                    {
                        var old = Read(versions[i]);
                        if (!old.Source.Equals(source, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(versions[i]);
                        (i < keep - 1 ? protectedHashes : expired).UnionWith(old.Files.Select(f => f.Digest));
                    }
                    foreach (string path in versions.Skip(keep - 1)) File.Delete(path);
                    foreach (var digest in expired.Except(protectedHashes))
                    {
                        string path = Blob(dir, digest);
                        if (File.Exists(path)) { Plain(path); File.Delete(path); }
                    }
                }
                Diagnostics.Record(L("Snapshot saved","Записан архив")+"   "+snapshot.Files.Count);
                return L("Files: ", "Файлове: ") + snapshot.Files.Count + L("   New objects: ", "   Нови обекти: ") + added + "\n" + target;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal static string Restore(string version, string parent)
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(version));
            var output = Path.Combine(Path.GetFullPath(parent), "OrclWAMP-" + Guid.NewGuid().ToString("N"));
            Separate(output, dir);
            using var guard = Lock(dir, true);
            var m = Read(version);
            Directory.CreateDirectory(output);
            try
            {
                foreach (var f in m.Files)
                {
                    string path = Child(output, f.Name);
                    string blob = Blob(dir, f.Digest);
                    Plain(blob);
                    File.Copy(blob, path, false);
                    if (Hash(path) != f.Digest) throw new InvalidDataException(f.Name);
                    File.SetLastWriteTimeUtc(path, new DateTime(f.Modified, DateTimeKind.Utc));
                }
                Diagnostics.Record(L("Snapshot extracted","Извлечен архив"));return output;
            }
            catch
            {
                try { Directory.Delete(output, true); } catch { }
                throw;
            }
        }

        internal static string Compare(string older, string newer)
        {
            var a = Read(older).Files.ToDictionary(f => f.Name, f => f.Digest, StringComparer.OrdinalIgnoreCase);
            var b = Read(newer).Files.ToDictionary(f => f.Name, f => f.Digest, StringComparer.OrdinalIgnoreCase);
            var lines = b.Keys.Where(k => !a.ContainsKey(k)).Select(k => "+ " + k)
                .Concat(a.Keys.Where(k => !b.ContainsKey(k)).Select(k => "− " + k))
                .Concat(a.Keys.Where(k => b.ContainsKey(k) && a[k] != b[k]).Select(k => "~ " + k)).ToList();
            return L("Differences: ", "Разлики: ") + lines.Count + "\n" + string.Join("\n", lines.Take(100)) + (lines.Count > 100 ? "\n…" : "");
        }

        static string TaskName => "OrclWAMP snapshots " + Ui.CurrentSid();

        internal static string TaskXml(int frequency, int hour)
        {
            if (frequency < 0 || frequency > 2 || hour < 0 || hour > 23) throw new ArgumentOutOfRangeException();
            var when = DateTime.Today.AddHours(hour);
            if (when <= DateTime.Now) when = when.AddDays(1);
            var s = new UpdateSchedule { Day = when.DayOfWeek, Hour = hour };
            var doc = XDocument.Parse(s.ToXml(System.Windows.Forms.Application.ExecutablePath, Ui.CurrentSid()));
            XNamespace ns = doc.Root.Name.Namespace;
            doc.Descendants(ns + "Description").Single().Value = "OrclWAMP incremental file backup";
            doc.Descendants(ns + "Arguments").Single().Value = "/snapshot";
            var weekly = doc.Descendants(ns + "ScheduleByWeek").Single();
            if (frequency == 0) weekly.ReplaceWith(new XElement(ns + "ScheduleByDay", new XElement(ns + "DaysInterval", 1)));
            if (frequency == 2)
            {
                var months = new[] { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
                weekly.ReplaceWith(new XElement(ns + "ScheduleByMonth", new XElement(ns + "DaysOfMonth", new XElement(ns + "Day", 1)),
                    new XElement(ns + "Months", months.Select(m => new XElement(ns + m)))));
            }
            return doc.ToString();
        }

        internal static string Schedule(string source, string destination, int keep, int frequency, int hour)
        {
            if (UpdateSchedule.ExeOnRemovableDrive()) throw new IOException(L("Run OrclWAMP from a local drive.", "Стартирайте OrclWAMP от локален диск."));
            if (keep < 1 || keep > 365) throw new ArgumentOutOfRangeException(nameof(keep));
            source = CheckedFolder(source);
            destination = CheckedFolder(destination);
            Separate(source, Path.Combine(destination, Folder));
            var xml = TaskXml(frequency, hour);
            var settings = new Dictionary<string, string> { ["SnapshotInput"] = source, ["SnapshotOutput"] = destination,
                ["SnapshotKeep"] = keep.ToString(), ["SnapshotFrequency"] = frequency.ToString(), ["SnapshotHour"] = hour.ToString() };
            var old = settings.Keys.ToDictionary(k => k, k => AppSettings.Get(k) ?? "");
            if (!AppSettings.Set(settings)) throw new IOException(L("Could not save schedule.", "Графикът не е записан."));
            try { UpdateSchedule.Register(TaskName, xml); }
            catch { AppSettings.Set(old); throw; }
            return L("Saved. Keep this executable in place.", "Записано. Не местете изпълнимия файл.");
        }

        internal static string UnSchedule()
        {
            UpdateSchedule.Delete(TaskName);
            AppSettings.Set("SnapshotFrequency", "");
            return L("Schedule disabled.", "Графикът е изключен.");
        }

        internal static int RunScheduled()
        {
            try
            {
                var settings = AppSettings.Snapshot();
                if (settings == null || !int.TryParse(settings["SnapshotFrequency"], out int frequency) || frequency < 0 || frequency > 2) return 2;
                var result = Capture(settings["SnapshotInput"], settings["SnapshotOutput"], int.Parse(settings["SnapshotKeep"]));
                AppSettings.Set("SnapshotResult", DateTime.Now.ToString("g") + "   " + result.Split('\n')[0]);
                return 0;
            }
            catch (Exception ex)
            {
                AppSettings.Set("SnapshotResult", DateTime.Now.ToString("g") + L("   Failed: ", "   Грешка: ") + ex.Message.Replace('\r',' ').Replace('\n',' '));
                return 1;
            }
        }
    }
}
