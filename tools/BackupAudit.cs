using System;
using System.IO;
using System.Linq;
using System.Threading;
using OrclWAMP;

static class BackupAudit
{
    static void Check(bool success, string label)
    {
        if (!success) throw new Exception(label);
        Console.WriteLine("OK " + label);
    }

    static int ActionCount(RestoreWindow window)
    {
        var actions = (System.Windows.Controls.WrapPanel)System.Windows.LogicalTreeHelper.FindLogicalNode(window, "RestoreActions");
        return actions.Children.Count;
    }

    static void Reject(Action action, string label)
    {
        try { action(); } catch (Exception e) when (e is IOException || e is InvalidDataException || e is Secrets.WrongPasswordException || e is OperationCanceledException)
        { Check(true, label); return; }
        throw new Exception("Allowed " + label);
    }

    [STAThread] static void Main()
    { OrclWAMP.Diagnostics.SuppressHistory=true;
        string temp = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            string root = Directory.CreateDirectory(Path.Combine(temp, "package")).FullName;
            string manifest = Path.Combine(root, Program.ManifestFileName);
            string files = Directory.CreateDirectory(Path.Combine(root, PersonalFiles.FolderName)).FullName;
            string path = Path.Combine(files, "личен.txt");
            File.WriteAllBytes(path, new byte[400000]);
            var m = new Manifest();
            m.Save(manifest);
            Integrity.Verify(manifest);
            Check(!Manifest.Load(manifest).Indexed, "legacy manifest");
            File.Delete(manifest);
            Reject(() => Integrity.Seal(root, m, new CancellationToken(true)), "cancelled seal");
            Check(!File.Exists(manifest), "cancel leaves no manifest");
            Integrity.Seal(root, m, default);
            Integrity.Verify(manifest);
            Check(Manifest.Load(manifest).Indexed && !m.Indexed, "sealed copy");
            File.AppendAllText(path, "x");
            Reject(() => Integrity.Verify(manifest), "changed file");
            File.Delete(path);
            Reject(() => Integrity.Verify(manifest), "missing file");
            File.WriteAllBytes(path, new byte[400000]);
            foreach (var bad in new[] { @"..\escape", @"C:\foo", @"a:stream", @"NUL.txt", @"abc/xyz", "name." })
                Reject(() => Integrity.Child(root, bad), bad);
            string archive = Path.Combine(temp, "package.owa"), pw = "example-test-password";
            IntegrityArchive.Pack(manifest, archive, pw);
            string unlocked = IntegrityArchive.Unpack(archive, temp, pw);
            Check(Integrity.Hash(path) == Integrity.Hash(Path.Combine(unlocked, PersonalFiles.FolderName, "личен.txt")), "encrypted archive roundtrip");
            Reject(() => IntegrityArchive.Unpack(archive, temp, pw+"!"), "wrong password");
            using (var stream = File.OpenWrite(archive)) { stream.Position = 80; stream.SetLength(81); }
            Reject(() => IntegrityArchive.Unpack(archive, temp, pw), "truncated archive");
            File.Delete(Path.Combine(root, Integrity.Index));
            Reject(() => Integrity.Verify(manifest), "missing index");
            string pending = Path.Combine(temp, "pending");
            BackupResume.Write(pending, new[] { 1, 4 });
            Check(BackupResume.Read(pending, 5).SetEquals(new[] { 1, 4 }), "queue after restart");
            Check(BackupResume.Read(pending, 4) == null, "reject out-of-range");
            BackupResume.Write(pending, new[] { 4 });
            Check(BackupResume.Read(pending, 5).SetEquals(new[] { 4 }), "atomic queue replacement");
            BackupResume.Write(pending, Array.Empty<int>());
            Check(!File.Exists(pending), "completed queue cleanup");
            var preview = new RestorePreview(m, m.Packages, true, false);
            Check(preview.Content != null, "WPF preview without install");
            preview.Close();
            var input = Directory.CreateDirectory(Path.Combine(temp, "source")).FullName;
            string data = Path.Combine(input, "data.txt");
            File.WriteAllText(data, "first");
            string store = Path.Combine(temp, BackupStore.Folder);
            Reject(() => BackupStore.Capture(input, input, 2), "recursive backup");
            BackupStore.Capture(input, temp, 2);
            File.WriteAllText(Path.Combine(input, "copy.txt"), "first");
            BackupStore.Capture(input, temp, 2);
            Check(Directory.GetFiles(store, "*.blob").Length == 1, "content reuse");
            var list = BackupStore.List(store);
            Check(BackupStore.Compare(list[1], list[0]).Contains("copy.txt"), "compare");
            File.WriteAllText(data, "second");
            BackupStore.Capture(input, temp, 2);
            list = BackupStore.List(store);
            Check(list.Length == 2, "retention");
            string restore = BackupStore.Restore(list[0], temp);
            Check(File.ReadAllText(Path.Combine(restore, "data.txt")) == "second" &&
                File.ReadAllText(Path.Combine(restore, "copy.txt")) == "first", "extract shared objects");
            File.AppendAllText(Directory.GetFiles(store, "*.blob").First(), "bad");
            Reject(() => BackupStore.Restore(list[0], temp), "corrupt object");
            for (int i = 0; i < 3; i++)
            {
                string xml = BackupStore.TaskXml(i, 20);
                Check(xml.Contains("LeastPrivilege") && xml.Contains("/snapshot") &&
                    xml.Contains(new[]{"ScheduleByDay","ScheduleByWeek","ScheduleByMonth"}[i]), "schedule XML " + i);
            }
            new BackupWindow().Close();
            new IntegrityWindow().Close();
            m.Packages.Add(new PackageRef { Name = "Example", Id = "Example.App" });
            var window = new RestoreWindow(m, manifest);
            window.Measure(new System.Windows.Size(980, 710));
            Check(window.Content != null, "WPF restore layout");
            window.Close();
            var exe = Path.Combine(temp, "fixture.exe");
            File.WriteAllText(exe, "non-executable fixture");
            string package = Path.Combine(temp, "new-package");
            string packageManifest = Path.Combine(package, Program.ManifestFileName);
            PackageWriter.Write(package, m, exe);
            Integrity.Verify(packageManifest);
            Check(Manifest.Load(packageManifest).Packages.Single().Id == "Example.App", "apps-only package");
            var oldHash = Integrity.Hash(packageManifest);
            Reject(() => PackageWriter.Write(package, m, exe + ".missing"), "staging failure");
            Check(Integrity.Hash(packageManifest) == oldHash && !Directory.GetDirectories(temp, ".orcl-*").Any(), "original preserved and staging removed");
            string displaced = package + ".backup";
            Reject(() => PackageWriter.Publish(package + ".missing", package, displaced), "publication failure after relocation");
            Check(Integrity.Hash(packageManifest) == oldHash && !Directory.Exists(displaced), "rollback restores original path");
            string unrelated = Directory.CreateDirectory(Path.Combine(temp, "unrelated")).FullName;
            string sentinel = Path.Combine(Directory.CreateDirectory(Path.Combine(unrelated, PersonalFiles.FolderName)).FullName, "private.txt");
            File.WriteAllText(sentinel, "unchanged");
            Reject(() => PackageWriter.Write(unrelated, m, exe), "existing non-package directory");
            Check(File.ReadAllText(sentinel) == "unchanged", "unrelated data survives");
            var opt = new PackageWriter.Options { Folders = new[] { new FolderData { SourcePath = temp } } };
            Reject(() => PackageWriter.Write(package, m, exe, opt), "package inside source");
            opt.Folders[0].SourcePath = Path.Combine(package, "inner");
            Reject(() => PackageWriter.Write(package, m, exe, opt), "source inside package");
            var settingsOnly = new Manifest();
            PackageWriter.Write(package, settingsOnly, exe, new PackageWriter.Options { SettingsIds = new[] { "mouse" } });
            Integrity.Verify(packageManifest);
            Check(Manifest.Load(packageManifest).Packages.Count == 0 &&
                  File.Exists(Path.Combine(package, WinSettings.FolderName, WinSettings.FileName)), "settings-only package");
            var retained = Directory.GetDirectories(temp, "new-package-previous-*").Single();
            Check(Integrity.Hash(Path.Combine(retained, Program.ManifestFileName)) == oldHash, "previous package retained");
            var emptyRestore = new RestoreWindow(settingsOnly, packageManifest);
            emptyRestore.Measure(new System.Windows.Size(980,710));
            Check(emptyRestore.Content != null, "settings-only WPF restore");
            Check(ActionCount(emptyRestore) == 2, "settings and advanced routes");
            emptyRestore.Close();
            var sample = Directory.CreateDirectory(Path.Combine(temp, "ui-fixture")).FullName;
            foreach (var routePath in new[] {
                Path.Combine(WinSettings.FolderName, WinSettings.FileName),
                Path.Combine(AppConfigs.FolderName, AppConfigs.FileName),
                Path.Combine(PersonalFiles.FolderName, PersonalFiles.FileName) })
            {
                var name = Path.Combine(sample, routePath);
                Directory.CreateDirectory(Path.GetDirectoryName(name));
                File.WriteAllText(name, "{}");
            }
            var direct = new Manifest();
            direct.ManualApps.Add(new ManualApp { Name = "Example" });
            var allRoutes = new RestoreWindow(direct, Path.Combine(sample, Program.ManifestFileName));
            allRoutes.Measure(new System.Windows.Size(680, 520));
            Check(ActionCount(allRoutes) == 5, "four direct actions and advanced fallback");
            allRoutes.Close();
            var standalone = new RestoreWindow(direct, Path.Combine(sample, "another-profile.json"));
            Check(ActionCount(standalone) == 2, "standalone profile excludes unrelated payload folders");
            standalone.Close();
            var update = new UpdateSchedule { Day = DayOfWeek.Wednesday, Hour = 16, Minute = 30 };
            string task = update.ToXml(exe, Ui.CurrentSid());
            Check(task.Contains("/upgrade /unattended") && !task.Contains("/snapshot") &&
                UpdateSchedule.Parse(task).Day == DayOfWeek.Wednesday, "weekly updates independent of snapshots");
            Reject(() => BackupStore.Capture(".", temp, 2), "relative source path");
        }
        finally { Directory.Delete(temp, true); }
    }
}
