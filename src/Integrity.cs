using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace OrclWAMP
{
    // Detect accidental corruption. A plain index does not establish who created the package.
    internal static class Integrity
    {
        internal const string Index = "OrclWAMP.sha256";
        internal static string L(string en, string bg) => Lang.IsBg ? bg : en;
        internal static string Hash(string path, CancellationToken token = default)
        {
            using var input = File.OpenRead(path);
            using var hash = SHA256.Create();
            byte[] buffer = new byte[128 * 1024];
            int n;
            while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                hash.TransformBlock(buffer, 0, n, null, 0);
            }
            hash.TransformFinalBlock(buffer, 0, 0);
            return BitConverter.ToString(hash.Hash).Replace("-", "");
        }

        internal static void Plain(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException(L("Links are not supported: ", "Връзките не се поддържат: ") + path);
        }

        internal static IEnumerable<string> Walk(string dir)
        {
            Plain(dir);
            foreach (var path in Directory.EnumerateFileSystemEntries(dir))
            {
                Plain(path);
                if (Directory.Exists(path))
                {
                    foreach (var file in Walk(path)) yield return file;
                }
                else yield return path;
            }
        }

        internal static IEnumerable<string> Payload(string dir)
        {
            foreach (var name in new[] { PackageWriter.ExeName, PackageWriter.ReportName, "Install.cmd",
                "winget-packages.json", "Install-Fallback.ps1", "README.txt", Secrets.FileName })
            {
                string path = Path.Combine(dir, name);
                if (File.Exists(path)) { Plain(path); yield return name; }
            }
            foreach (string folder in new[] { WinSettings.FolderName, AppConfigs.FolderName, PersonalFiles.FolderName })
            {
                string path = Path.Combine(dir, folder);
                if (Directory.Exists(path))
                    foreach (var file in Walk(path)) yield return file.Substring(dir.Length + 1);
            }
        }

        static IEnumerable<string> Lines(string dir, string manifest, CancellationToken token)
        {
            yield return Hash(manifest, token) + "\t" + Program.ManifestFileName;
            foreach (string file in Payload(dir).OrderBy(f => f, StringComparer.Ordinal))
                yield return Hash(Path.Combine(dir, file), token) + "\t" + file;
        }

        internal static void Seal(string dir, Manifest m, CancellationToken token)
        {
            dir = Path.GetFullPath(dir).TrimEnd('\\');
            string temp = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                var copy = Json.Parse<Manifest>(Json.Serialize(m));
                copy.CreatorVersion = Program.VersionText;
                copy.Indexed = true;
                copy.Save(temp);
                var index = Path.Combine(dir, Index);
                if (File.Exists(index)) Plain(index);
                File.WriteAllLines(index, Lines(dir, temp, token), new UTF8Encoding(false));
                token.ThrowIfCancellationRequested();
                File.Move(temp, Path.Combine(dir, Program.ManifestFileName));
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public static void Verify(string manifest)
        {
            manifest = Path.GetFullPath(manifest);
            string dir = Path.GetDirectoryName(manifest);
            string index = Path.Combine(dir, Index);
            bool standard = Path.GetFileName(manifest).Equals(Program.ManifestFileName, StringComparison.OrdinalIgnoreCase);
            if ((!standard || !File.Exists(index)) && !Manifest.Load(manifest).Indexed) return;
            if (!standard || !File.Exists(index)) throw new InvalidDataException(L("Missing package checksum file or renamed manifest.", "Липсва файлът с контролни суми или името на пакета е променено."));
            Plain(index);
            Plain(manifest);
            if (!Lines(dir, manifest, default).SequenceEqual(File.ReadLines(index)))
                throw new InvalidDataException(L("The package has changed or is incomplete. Make another copy from the original.", "Пакетът е променен или непълен. Копирайте го отново от оригинала."));
        }

        // Extraction never overwrites existing files, resolves links or accepts absolute/parent/ADS paths.
        internal static string Child(string dir, string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 32767 ||
                name.Split('\\').Any(p => p.Length == 0 || p.EndsWith(".") || p.EndsWith(" ") ||
                    p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    System.Text.RegularExpressions.Regex.IsMatch(p.Split('.')[0].TrimEnd(), @"^(?i:con|prn|aux|nul|com[0-9¹²³]|lpt[0-9¹²³]|conin\$|conout\$)$")))
                throw new InvalidDataException(L("Unsafe archive path.", "Невалиден архивен път."));
            var path = Path.Combine(dir, name);
            string parent = dir;
            Plain(dir);
            string[] parts = name.Split('\\');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                parent = Path.Combine(parent, parts[i]);
                Directory.CreateDirectory(parent);
                Plain(parent);
            }
            return path;
        }
    }
}
