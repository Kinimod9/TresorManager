using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace TresorManager
{
    public sealed class ProtectedSessionSecret : IDisposable
    {
        private byte[] _protectedData;
        private byte[] _entropy;

        public ProtectedSessionSecret(string secret)
        {
            _entropy = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(_entropy);
            }

            byte[] raw = Encoding.UTF8.GetBytes(secret ?? "");
            try
            {
                _protectedData = ProtectedData.Protect(raw, _entropy, DataProtectionScope.CurrentUser);
            }
            finally
            {
                Array.Clear(raw, 0, raw.Length);
            }
        }

        public bool IsValid
        {
            get { return _protectedData != null && _protectedData.Length > 0; }
        }

        public T UseSecret<T>(Func<string, T> action)
        {
            if (_protectedData == null) throw new ObjectDisposedException("ProtectedSessionSecret");
            byte[] raw = ProtectedData.Unprotect(_protectedData, _entropy, DataProtectionScope.CurrentUser);
            try
            {
                string plain = Encoding.UTF8.GetString(raw);
                return action(plain);
            }
            finally
            {
                Array.Clear(raw, 0, raw.Length);
            }
        }

        public void UseSecret(Action<string> action)
        {
            UseSecret<int>(s => { action(s); return 0; });
        }

        public void Dispose()
        {
            if (_protectedData != null)
            {
                Array.Clear(_protectedData, 0, _protectedData.Length);
                _protectedData = null;
            }
            if (_entropy != null)
            {
                Array.Clear(_entropy, 0, _entropy.Length);
                _entropy = null;
            }
        }
    }

    public static class VaultCrypto
    {
        private static readonly byte[] MagicBytes = Encoding.ASCII.GetBytes("K9VT1");
        private const int SaltLength = 16;
        private const int IvLength = 16;
        private const int HmacLength = 32;
        private const int HeaderLength = 5 + SaltLength + IvLength; // 37 bytes
        private const int Iterations = 300000;
        private const int BufferSize = 65536;

        private static void DeriveKeys(string password, byte[] salt, out byte[] aesKey, out byte[] hmacKey)
        {
            byte[] pwBytes = Encoding.UTF8.GetBytes(password ?? "");
            try
            {
                using (var kdf = new Rfc2898DeriveBytes(pwBytes, salt, Iterations, HashAlgorithmName.SHA256))
                {
                    byte[] material = kdf.GetBytes(64);
                    aesKey = new byte[32];
                    hmacKey = new byte[32];
                    Buffer.BlockCopy(material, 0, aesKey, 0, 32);
                    Buffer.BlockCopy(material, 32, hmacKey, 0, 32);
                    Array.Clear(material, 0, material.Length);
                }
            }
            finally
            {
                Array.Clear(pwBytes, 0, pwBytes.Length);
            }
        }

        public static void LockFolder(string folderPath, string outVaultPath, string password, bool secureShredTemp = true)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                throw new DirectoryNotFoundException("Arbeitsordner nicht gefunden: " + folderPath);
            }

            string outDir = Path.GetDirectoryName(outVaultPath);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
            {
                Directory.CreateDirectory(outDir);
            }

            string tempRoot = Directory.Exists(VaultConfig.CoreRoot) ? VaultConfig.CoreRoot : Path.GetTempPath();
            string tempZip = Path.Combine(tempRoot, ".tmp_zip_" + Guid.NewGuid().ToString("N") + ".zip");

            try
            {
                ZipFile.CreateFromDirectory(folderPath, tempZip, CompressionLevel.Optimal, false);
                EncryptFileToVault(tempZip, outVaultPath, password);
            }
            finally
            {
                SafeDeleteFile(tempZip, secureShredTemp);
            }
        }

        public static bool VerifyPassword(string inVaultPath, string password)
        {
            using (var fs = File.Open(inVaultPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] salt, iv;
                long cipherLen;
                ReadAndValidateHeader(fs, out salt, out iv, out cipherLen);

                byte[] aesKey, hmacKey;
                DeriveKeys(password, salt, out aesKey, out hmacKey);
                try
                {
                    return VerifyStreamHmac(fs, salt, iv, cipherLen, hmacKey);
                }
                finally
                {
                    Array.Clear(aesKey, 0, aesKey.Length);
                    Array.Clear(hmacKey, 0, hmacKey.Length);
                }
            }
        }

        public static void UnlockFolder(string inVaultPath, string folderPath, string password, bool secureShredTemp = true)
        {
            string tempRoot = Directory.Exists(VaultConfig.CoreRoot) ? VaultConfig.CoreRoot : Path.GetTempPath();
            string tempZip = Path.Combine(tempRoot, ".tmp_dec_" + Guid.NewGuid().ToString("N") + ".zip");
            bool createdFolder = !Directory.Exists(folderPath);

            try
            {
                DecryptVaultToFile(inVaultPath, tempZip, password);

                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }
                VaultConfig.ApplyHiddenAndNoIndex(folderPath, false);
                ExtractZipSafely(tempZip, folderPath);
                MarkNoIndexRecursive(folderPath);
            }
            catch
            {
                if (createdFolder && Directory.Exists(folderPath))
                {
                    TryDeleteDirectoryWithRetries(folderPath, secureShredTemp);
                }
                throw;
            }
            finally
            {
                SafeDeleteFile(tempZip, secureShredTemp);
            }
        }

        public static void ReencryptVault(string vaultPath, string oldPassword, string newPassword, bool secureShredTemp = true)
        {
            string tempRoot = Directory.Exists(VaultConfig.CoreRoot) ? VaultConfig.CoreRoot : Path.GetTempPath();
            string tempZip = Path.Combine(tempRoot, ".tmp_reenc_" + Guid.NewGuid().ToString("N") + ".zip");

            try
            {
                DecryptVaultToFile(vaultPath, tempZip, oldPassword);
                EncryptFileToVault(tempZip, vaultPath, newPassword);
            }
            finally
            {
                SafeDeleteFile(tempZip, secureShredTemp);
            }
        }

        public static void CopyDirectoryContents(string sourceDir, string destDir)
        {
            if (string.IsNullOrWhiteSpace(sourceDir) || !Directory.Exists(sourceDir))
            {
                throw new DirectoryNotFoundException("Quellordner nicht gefunden: " + sourceDir);
            }

            string fullSrc = Path.GetFullPath(sourceDir).TrimEnd('\\');
            string fullDst = Path.GetFullPath(destDir).TrimEnd('\\');
            if (fullDst.Equals(fullSrc, StringComparison.OrdinalIgnoreCase) ||
                fullDst.StartsWith(fullSrc + "\\", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Zielordner darf nicht innerhalb des Quellordners liegen.");
            }

            Directory.CreateDirectory(destDir);
            VaultConfig.ApplyHiddenAndNoIndex(destDir, false);

            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
                try
                {
                    File.SetAttributes(destFile, FileAttributes.Normal | FileAttributes.NotContentIndexed);
                }
                catch { }
            }

            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                try
                {
                    var di = new DirectoryInfo(subDir);
                    if ((di.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                }
                catch { continue; }

                string destSub = Path.Combine(destDir, Path.GetFileName(subDir));
                CopyDirectoryContents(subDir, destSub);
            }
        }

        private static void EncryptFileToVault(string plainFilePath, string outVaultPath, string password)
        {
            string tempVault = outVaultPath + ".tmp_" + Guid.NewGuid().ToString("N");
            byte[] salt = new byte[SaltLength];
            byte[] iv = new byte[IvLength];

            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
                rng.GetBytes(iv);
            }

            byte[] aesKey, hmacKey;
            DeriveKeys(password, salt, out aesKey, out hmacKey);

            try
            {
                using (var outFs = File.Open(tempVault, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var hmac = new HMACSHA256(hmacKey))
                {
                    outFs.Write(MagicBytes, 0, MagicBytes.Length);
                    outFs.Write(salt, 0, salt.Length);
                    outFs.Write(iv, 0, iv.Length);

                    hmac.TransformBlock(MagicBytes, 0, MagicBytes.Length, null, 0);
                    hmac.TransformBlock(salt, 0, salt.Length, null, 0);
                    hmac.TransformBlock(iv, 0, iv.Length, null, 0);

                    using (var aes = Aes.Create())
                    {
                        aes.KeySize = 256;
                        aes.Mode = CipherMode.CBC;
                        aes.Padding = PaddingMode.PKCS7;
                        aes.Key = aesKey;
                        aes.IV = iv;

                        using (var tee = new HmacTeeWriteStream(outFs, hmac))
                        using (var crypto = new CryptoStream(tee, aes.CreateEncryptor(), CryptoStreamMode.Write))
                        using (var inFs = File.Open(plainFilePath, FileMode.Open, FileAccess.Read, FileShare.None))
                        {
                            byte[] buffer = new byte[BufferSize];
                            int read;
                            while ((read = inFs.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                crypto.Write(buffer, 0, read);
                            }
                            crypto.FlushFinalBlock();
                            Array.Clear(buffer, 0, buffer.Length);
                        }
                    }

                    hmac.TransformFinalBlock(new byte[0], 0, 0);
                    byte[] tag = hmac.Hash;
                    outFs.Write(tag, 0, tag.Length);
                    outFs.Flush(true);
                }

                ReplaceFileSafely(tempVault, outVaultPath);
            }
            catch
            {
                SafeDeleteFile(tempVault, false);
                throw;
            }
            finally
            {
                Array.Clear(aesKey, 0, aesKey.Length);
                Array.Clear(hmacKey, 0, hmacKey.Length);
            }
        }

        private static void DecryptVaultToFile(string inVaultPath, string outPlainPath, string password)
        {
            using (var fs = File.Open(inVaultPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] salt, iv;
                long cipherLen;
                ReadAndValidateHeader(fs, out salt, out iv, out cipherLen);

                byte[] aesKey, hmacKey;
                DeriveKeys(password, salt, out aesKey, out hmacKey);

                try
                {
                    if (!VerifyStreamHmac(fs, salt, iv, cipherLen, hmacKey))
                    {
                        throw new UnauthorizedAccessException("Falsches Passwort!");
                    }

                    fs.Seek(HeaderLength, SeekOrigin.Begin);

                    using (var aes = Aes.Create())
                    {
                        aes.KeySize = 256;
                        aes.Mode = CipherMode.CBC;
                        aes.Padding = PaddingMode.PKCS7;
                        aes.Key = aesKey;
                        aes.IV = iv;

                        using (var sub = new BoundedReadStream(fs, cipherLen))
                        using (var crypto = new CryptoStream(sub, aes.CreateDecryptor(), CryptoStreamMode.Read))
                        using (var outFs = File.Open(outPlainPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            byte[] buffer = new byte[BufferSize];
                            int read;
                            while ((read = crypto.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                outFs.Write(buffer, 0, read);
                            }
                            outFs.Flush(true);
                            Array.Clear(buffer, 0, buffer.Length);
                        }
                    }
                }
                finally
                {
                    Array.Clear(aesKey, 0, aesKey.Length);
                    Array.Clear(hmacKey, 0, hmacKey.Length);
                }
            }
        }

        private static void ReadAndValidateHeader(FileStream fs, out byte[] salt, out byte[] iv, out long cipherLen)
        {
            long minLen = HeaderLength + 16 + HmacLength;
            if (fs.Length < minLen)
            {
                throw new InvalidDataException("Tresor-Datei ist beschädigt oder ungültig.");
            }

            fs.Seek(0, SeekOrigin.Begin);
            byte[] magic = ReadExact(fs, MagicBytes.Length);
            for (int i = 0; i < MagicBytes.Length; i++)
            {
                if (magic[i] != MagicBytes[i])
                {
                    throw new InvalidDataException("Unbekanntes Tresor-Format.");
                }
            }

            salt = ReadExact(fs, SaltLength);
            iv = ReadExact(fs, IvLength);
            cipherLen = fs.Length - HeaderLength - HmacLength;

            if (cipherLen <= 0 || (cipherLen % 16) != 0)
            {
                throw new InvalidDataException("Tresor-Datei hat eine ungültige Blocklänge.");
            }
        }

        private static bool VerifyStreamHmac(FileStream fs, byte[] salt, byte[] iv, long cipherLen, byte[] hmacKey)
        {
            fs.Seek(HeaderLength, SeekOrigin.Begin);
            byte[] expectedTag;
            using (var hmac = new HMACSHA256(hmacKey))
            {
                hmac.TransformBlock(MagicBytes, 0, MagicBytes.Length, null, 0);
                hmac.TransformBlock(salt, 0, salt.Length, null, 0);
                hmac.TransformBlock(iv, 0, iv.Length, null, 0);

                byte[] buffer = new byte[BufferSize];
                long remaining = cipherLen;
                while (remaining > 0)
                {
                    int toRead = (int)Math.Min(buffer.Length, remaining);
                    int read = fs.Read(buffer, 0, toRead);
                    if (read <= 0)
                    {
                        throw new EndOfStreamException("Unerwartetes Ende der Tresor-Datei.");
                    }
                    hmac.TransformBlock(buffer, 0, read, null, 0);
                    remaining -= read;
                }
                hmac.TransformFinalBlock(new byte[0], 0, 0);
                expectedTag = hmac.Hash;
            }

            byte[] fileTag = ReadExact(fs, HmacLength);
            int diff = 0;
            for (int i = 0; i < HmacLength; i++)
            {
                diff |= (fileTag[i] ^ expectedTag[i]);
            }
            return diff == 0;
        }

        private static byte[] ReadExact(Stream s, int count)
        {
            byte[] buf = new byte[count];
            int total = 0;
            while (total < count)
            {
                int r = s.Read(buf, total, count - total);
                if (r <= 0) throw new EndOfStreamException("Unerwartetes Dateiende.");
                total += r;
            }
            return buf;
        }

        private static void ExtractZipSafely(string zipPath, string destinationDir)
        {
            string fullDest = Path.GetFullPath(destinationDir);
            if (!fullDest.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            {
                fullDest += Path.DirectorySeparatorChar;
            }

            using (var archive = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in archive.Entries)
                {
                    string targetPath = Path.GetFullPath(Path.Combine(fullDest, entry.FullName));
                    if (!targetPath.StartsWith(fullDest, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("Ungültiger Pfad im Archiv erkannt (Zip-Slip-Schutz).");
                    }

                    if (string.IsNullOrEmpty(entry.Name) || entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                    {
                        Directory.CreateDirectory(targetPath);
                    }
                    else
                    {
                        string parent = Path.GetDirectoryName(targetPath);
                        if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                        {
                            Directory.CreateDirectory(parent);
                        }
                        entry.ExtractToFile(targetPath, true);
                    }
                }
            }
        }

        private static void ReplaceFileSafely(string sourceTempFile, string destinationFile)
        {
            if (!File.Exists(destinationFile))
            {
                File.Move(sourceTempFile, destinationFile);
                return;
            }

            string backupPath = destinationFile + ".bak_" + Guid.NewGuid().ToString("N");
            try
            {
                File.Replace(sourceTempFile, destinationFile, backupPath, true);
                SafeDeleteFile(backupPath, false);
            }
            catch
            {
                if (!File.Exists(destinationFile) && File.Exists(backupPath))
                {
                    try { File.Move(backupPath, destinationFile); } catch { }
                }
                SafeDeleteFile(backupPath, false);
                throw;
            }
        }

        public static bool TryDeleteDirectoryWithRetries(string dirPath, bool secureShred = true)
        {
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    if (!Directory.Exists(dirPath)) return true;
                    NormalizeAttributes(dirPath);
                    if (secureShred)
                    {
                        ShredFilesInDirectory(dirPath);
                    }
                    Directory.Delete(dirPath, true);
                    return true;
                }
                catch
                {
                    if (i < 3) Thread.Sleep(450);
                }
            }
            return !Directory.Exists(dirPath);
        }

        private static void MarkNoIndexRecursive(string dirPath)
        {
            try
            {
                VaultConfig.ApplyHiddenAndNoIndex(dirPath, false);
                foreach (string d in Directory.GetDirectories(dirPath, "*", SearchOption.AllDirectories))
                {
                    VaultConfig.ApplyHiddenAndNoIndex(d, false);
                }
                foreach (string f in Directory.GetFiles(dirPath, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var attrs = File.GetAttributes(f);
                        if ((attrs & FileAttributes.NotContentIndexed) == 0)
                        {
                            File.SetAttributes(f, attrs | FileAttributes.NotContentIndexed);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        private static void ShredFilesInDirectory(string dirPath)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(dirPath, "*", SearchOption.AllDirectories);
            }
            catch
            {
                return;
            }

            foreach (string file in files)
            {
                SafeDeleteFile(file, true);
            }
        }

        private static void NormalizeAttributes(string dirPath)
        {
            try
            {
                var rootInfo = new DirectoryInfo(dirPath);
                if ((rootInfo.Attributes & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System)) != 0)
                {
                    rootInfo.Attributes = FileAttributes.Normal;
                }

                foreach (string file in Directory.GetFiles(dirPath, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var attrs = File.GetAttributes(file);
                        if ((attrs & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System)) != 0)
                        {
                            File.SetAttributes(file, FileAttributes.Normal);
                        }
                    }
                    catch { }
                }

                foreach (string dir in Directory.GetDirectories(dirPath, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var di = new DirectoryInfo(dir);
                        if ((di.Attributes & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System)) != 0)
                        {
                            di.Attributes = FileAttributes.Normal;
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        private static void SafeDeleteFile(string path, bool secureShred)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try
            {
                File.SetAttributes(path, FileAttributes.Normal);

                if (secureShred)
                {
                    const long maxFullWipe = 64L * 1024L * 1024L;
                    const long edgeWipe = 32L * 1024L * 1024L;
                    try
                    {
                        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
                        {
                            long len = fs.Length;
                            if (len > 0)
                            {
                                byte[] noise = new byte[BufferSize];
                                using (var rng = RandomNumberGenerator.Create())
                                {
                                    if (len <= maxFullWipe)
                                    {
                                        OverwriteRange(fs, 0, len, noise, rng);
                                    }
                                    else
                                    {
                                        OverwriteRange(fs, 0, edgeWipe, noise, rng);
                                        OverwriteRange(fs, len - edgeWipe, edgeWipe, noise, rng);
                                    }
                                }
                                fs.Flush(true);
                                fs.SetLength(0);
                                fs.Flush(true);
                            }
                        }
                    }
                    catch { }
                }

                string targetToDelete = path;
                if (secureShred)
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(path);
                        if (!string.IsNullOrEmpty(dir))
                        {
                            string obfPath = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".tmp");
                            File.Move(path, obfPath);
                            targetToDelete = obfPath;
                        }
                    }
                    catch { }
                }

                File.Delete(targetToDelete);
            }
            catch { }
        }

        private static void OverwriteRange(FileStream fs, long offset, long length, byte[] buffer, RandomNumberGenerator rng)
        {
            fs.Seek(offset, SeekOrigin.Begin);
            long remaining = length;
            while (remaining > 0)
            {
                int chunk = (int)Math.Min(buffer.Length, remaining);
                rng.GetBytes(buffer);
                fs.Write(buffer, 0, chunk);
                remaining -= chunk;
            }
        }

        private sealed class HmacTeeWriteStream : Stream
        {
            private readonly Stream _inner;
            private readonly HashAlgorithm _hmac;

            public HmacTeeWriteStream(Stream inner, HashAlgorithm hmac)
            {
                _inner = inner;
                _hmac = hmac;
            }

            public override bool CanRead { get { return false; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return true; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override void Flush()
            {
                _inner.Flush();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                if (count <= 0) return;
                _inner.Write(buffer, offset, count);
                _hmac.TransformBlock(buffer, offset, count, null, 0);
            }

            public override int Read(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
        }

        private sealed class BoundedReadStream : Stream
        {
            private readonly Stream _inner;
            private long _remaining;

            public BoundedReadStream(Stream inner, long length)
            {
                _inner = inner;
                _remaining = length;
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_remaining <= 0) return 0;
                int toRead = (int)Math.Min(count, _remaining);
                int read = _inner.Read(buffer, offset, toRead);
                _remaining -= read;
                return read;
            }

            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }
}
