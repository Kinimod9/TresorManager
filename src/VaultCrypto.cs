using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace TresorManager
{
    public static class VaultCrypto
    {
        private static readonly byte[] MagicBytes = Encoding.ASCII.GetBytes("K9VT1");
        private const int Iterations = 300000;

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

        public static void LockFolder(string folderPath, string outVaultPath, string password)
        {
            string tempZip = Path.Combine(Path.GetTempPath(), "k9vault_" + Guid.NewGuid().ToString("N") + ".zip");
            string tempVault = outVaultPath + ".tmp";

            try
            {
                ZipFile.CreateFromDirectory(folderPath, tempZip, CompressionLevel.Optimal, false);
                byte[] plainBytes = File.ReadAllBytes(tempZip);

                byte[] salt = new byte[16];
                byte[] iv = new byte[16];
                using (var rng = RandomNumberGenerator.Create())
                {
                    rng.GetBytes(salt);
                    rng.GetBytes(iv);
                }

                byte[] aesKey, hmacKey;
                DeriveKeys(password, salt, out aesKey, out hmacKey);

                byte[] cipherBytes;
                try
                {
                    using (var aes = Aes.Create())
                    {
                        aes.KeySize = 256;
                        aes.Mode = CipherMode.CBC;
                        aes.Padding = PaddingMode.PKCS7;
                        aes.Key = aesKey;
                        aes.IV = iv;

                        using (var enc = aes.CreateEncryptor())
                        {
                            cipherBytes = enc.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
                        }
                    }

                    int payloadLen = MagicBytes.Length + salt.Length + iv.Length + cipherBytes.Length;
                    byte[] payload = new byte[payloadLen];
                    int offset = 0;
                    Buffer.BlockCopy(MagicBytes, 0, payload, offset, MagicBytes.Length); offset += MagicBytes.Length;
                    Buffer.BlockCopy(salt, 0, payload, offset, salt.Length); offset += salt.Length;
                    Buffer.BlockCopy(iv, 0, payload, offset, iv.Length); offset += iv.Length;
                    Buffer.BlockCopy(cipherBytes, 0, payload, offset, cipherBytes.Length);

                    byte[] tag;
                    using (var hmac = new HMACSHA256(hmacKey))
                    {
                        tag = hmac.ComputeHash(payload);
                    }

                    using (var fs = File.Open(tempVault, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(payload, 0, payload.Length);
                        fs.Write(tag, 0, tag.Length);
                    }

                    if (File.Exists(outVaultPath))
                    {
                        File.Delete(outVaultPath);
                    }
                    File.Move(tempVault, outVaultPath);
                }
                finally
                {
                    Array.Clear(aesKey, 0, aesKey.Length);
                    Array.Clear(hmacKey, 0, hmacKey.Length);
                }
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                try { if (File.Exists(tempVault)) File.Delete(tempVault); } catch { }
            }
        }

        public static void UnlockFolder(string inVaultPath, string folderPath, string password)
        {
            byte[] all = File.ReadAllBytes(inVaultPath);
            int minLen = MagicBytes.Length + 16 + 16 + 16 + 32;
            if (all.Length < minLen)
            {
                throw new InvalidDataException("Tresor-Datei ist beschädigt oder ungültig.");
            }

            for (int i = 0; i < MagicBytes.Length; i++)
            {
                if (all[i] != MagicBytes[i])
                {
                    throw new InvalidDataException("Unbekanntes Tresor-Format.");
                }
            }

            int payloadLen = all.Length - 32;
            byte[] payload = new byte[payloadLen];
            byte[] tag = new byte[32];
            Buffer.BlockCopy(all, 0, payload, 0, payloadLen);
            Buffer.BlockCopy(all, payloadLen, tag, 0, 32);

            int offset = MagicBytes.Length;
            byte[] salt = new byte[16];
            byte[] iv = new byte[16];
            Buffer.BlockCopy(payload, offset, salt, 0, 16); offset += 16;
            Buffer.BlockCopy(payload, offset, iv, 0, 16); offset += 16;

            int cipherLen = payloadLen - offset;
            byte[] cipherBytes = new byte[cipherLen];
            Buffer.BlockCopy(payload, offset, cipherBytes, 0, cipherLen);

            byte[] aesKey, hmacKey;
            DeriveKeys(password, salt, out aesKey, out hmacKey);

            try
            {
                byte[] expectedTag;
                using (var hmac = new HMACSHA256(hmacKey))
                {
                    expectedTag = hmac.ComputeHash(payload);
                }

                int diff = 0;
                for (int i = 0; i < 32; i++)
                {
                    diff |= (tag[i] ^ expectedTag[i]);
                }
                if (diff != 0)
                {
                    throw new UnauthorizedAccessException("Falsches Passwort!");
                }

                byte[] plainBytes;
                using (var aes = Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = aesKey;
                    aes.IV = iv;

                    using (var dec = aes.CreateDecryptor())
                    {
                        plainBytes = dec.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
                    }
                }

                string tempZip = Path.Combine(Path.GetTempPath(), "k9vault_dec_" + Guid.NewGuid().ToString("N") + ".zip");
                try
                {
                    File.WriteAllBytes(tempZip, plainBytes);
                    if (!Directory.Exists(folderPath))
                    {
                        Directory.CreateDirectory(folderPath);
                    }
                    ZipFile.ExtractToDirectory(tempZip, folderPath);
                }
                finally
                {
                    try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                }
            }
            finally
            {
                Array.Clear(aesKey, 0, aesKey.Length);
                Array.Clear(hmacKey, 0, hmacKey.Length);
            }
        }
    }
}
