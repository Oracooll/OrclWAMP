using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using static OrclWAMP.Integrity;

namespace OrclWAMP
{
    // OWA1 = tag[32] | magic[4] | salt[16] | iv[16] | encrypted package.
    // Encrypt-then-MAC. Validate the entire input under one read lock before creating output.
    internal static class IntegrityArchive
    {
        const int Magic = 0x3141574F;
        const int Iterations = 600000;
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        static byte[] Keys(string password, byte[] salt)
        {
            using var kdf = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256);
            return kdf.GetBytes(64);
        }

        static byte[] Tag(Stream file, byte[] keys)
        {
            file.Position = 32;
            using var hmac = new HMACSHA256(keys.Skip(32).ToArray());
            return hmac.ComputeHash(file);
        }

        static void Copy(Stream source, Stream destination, long length, byte[] buffer)
        {
            if (length < 0) throw new InvalidDataException();
            while (length > 0)
            {
                int n = source.Read(buffer, 0, (int)Math.Min(length, buffer.Length));
                if (n == 0) throw new EndOfStreamException();
                destination.Write(buffer, 0, n);
                length -= n;
            }
        }

        public static void Pack(string manifest, string destination, string password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
                throw new ArgumentException(L("Use at least 12 password characters.", "Използвайте парола от поне 12 знака."));
            Verify(manifest);
            if (!Manifest.Load(manifest).Indexed)
                throw new InvalidDataException(L("Create a new indexed migration package first.", "Първо създайте нов миграционен пакет с контролни суми."));
            string dir = Path.GetDirectoryName(Path.GetFullPath(manifest));
            if (Path.GetFullPath(destination).StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                throw new IOException(L("Save the archive outside the package.", "Запазете архива извън папката на пакета."));
            string temp = destination + "." + Guid.NewGuid().ToString("N") + ".part";
            var salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            byte[] keys = Keys(password, salt);
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                using (var aes = Aes.Create())
                {
                    aes.Key = keys.Take(32).ToArray();
                    aes.GenerateIV();
                    file.Position = 32;
                    file.Write(BitConverter.GetBytes(Magic), 0, 4);
                    file.Write(salt, 0, 16);
                    file.Write(aes.IV, 0, 16);
                    using (var cipher = new CryptoStream(file, aes.CreateEncryptor(), CryptoStreamMode.Write, true))
                    using (var writer = new BinaryWriter(cipher, Utf8))
                    {
                        var buffer = new byte[128 * 1024];
                        foreach (var name in new[] { Program.ManifestFileName, Index }.Concat(Payload(dir)))
                        {
                            byte[] bytes = Utf8.GetBytes(name);
                            writer.Write(bytes.Length);
                            writer.Write(bytes);
                            using var input = File.OpenRead(Path.Combine(dir, name));
                            writer.Write(input.Length);
                            Copy(input, cipher, input.Length, buffer);
                        }
                        writer.Write(0);
                    }
                    var tag = Tag(file, keys);
                    file.Position = 0;
                    file.Write(tag, 0, tag.Length);
                    file.Flush(true);
                }
                File.Move(temp, destination);
            }
            finally
            {
                Array.Clear(keys, 0, keys.Length);
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        public static string Unpack(string archive, string parent, string password)
        {
            using var file = File.OpenRead(archive);
            using var reader = new BinaryReader(file);
            byte[] tag = reader.ReadBytes(32);
            if (file.Length < 84 || reader.ReadInt32() != Magic) throw new InvalidDataException();
            byte[] keys = Keys(password, reader.ReadBytes(16));
            string dir = Path.Combine(parent, "OrclWAMP-" + Guid.NewGuid().ToString("N"));
            bool created = false;
            try
            {
                using var aes = Aes.Create();
                aes.Key = keys.Take(32).ToArray();
                aes.IV = reader.ReadBytes(16);
                byte[] expected = Tag(file, keys);
                int diff = 0;
                for (int i = 0; i < tag.Length; i++) diff |= tag[i] ^ expected[i];
                if (diff != 0) throw new Secrets.WrongPasswordException();
                file.Position = 68;
                using var cipher = new CryptoStream(file, aes.CreateDecryptor(), CryptoStreamMode.Read, true);
                using var plain = new BinaryReader(cipher, Utf8);
                var buffer = new byte[128 * 1024];
                Directory.CreateDirectory(dir);
                created = true;
                while (true)
                {
                    int size = plain.ReadInt32();
                    if (size == 0) break;
                    if (size < 0 || size > 131072) throw new InvalidDataException();
                    var path = Child(dir, Utf8.GetString(plain.ReadBytes(size)));
                    using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                    Copy(cipher, output, plain.ReadInt64(), buffer);
                }
                if (cipher.ReadByte() != -1) throw new InvalidDataException();
                Verify(Path.Combine(dir, Program.ManifestFileName));
                return dir;
            }
            catch
            {
                if (created) try { Directory.Delete(dir, true); } catch { }
                throw;
            }
            finally { Array.Clear(keys, 0, keys.Length); }
        }
    }
}
