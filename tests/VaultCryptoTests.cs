// Self-test for the vault format and VaultCrypto.
// Built and run by build.ps1 (and therefore by GitHub Actions) after the main build.
// Written in C# 5 because build.ps1 uses the .NET Framework 4 csc.exe.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;

namespace TresorManager.Tests
{
    public static class TestRunner
    {
        private const string Password = "Correct horse battery staple ä";
        private static int _passed;
        private static int _failed;
        private static string _root;

        public static int Main(string[] args)
        {
            _root = Path.Combine(Path.GetTempPath(), "TresorManagerTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            try
            {
                Run("Lock/unlock round trip keeps all files and folders", RoundTrip);
                Run("Vault file starts with the K9VT1 header", HeaderMagic);
                Run("VerifyPassword accepts the right and rejects a wrong password", VerifyPassword);
                Run("Unlock with a wrong password fails and creates no folder", WrongPasswordUnlock);
                Run("Changed ciphertext byte is rejected", TamperCiphertext);
                Run("Changed salt is rejected", TamperSalt);
                Run("Changed HMAC tag is rejected", TamperTag);
                Run("Unknown header is rejected", BadMagic);
                Run("Truncated file is rejected", Truncated);
                Run("Same folder and password give different vault bytes (random salt/IV)", RandomSaltAndIv);
                Run("Re-encrypting changes the password and keeps the content", Reencrypt);
                Run("Zip-Slip entry in a vault is refused", ZipSlip);
                Run("ProtectedSessionSecret returns the secret and refuses use after Dispose", SessionSecret);
            }
            finally
            {
                try { Directory.Delete(_root, true); } catch { }
            }

            Console.WriteLine();
            Console.WriteLine("Passed: " + _passed + ", failed: " + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("PASS  " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("FAIL  " + name);
                Console.WriteLine("      " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        // ---------- helpers ----------

        private static string NewDir(string label)
        {
            string p = Path.Combine(_root, label + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(p);
            return p;
        }

        private static string NewPath(string label)
        {
            return Path.Combine(_root, label + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        }

        private static string MakeSampleFolder()
        {
            string src = NewDir("src");
            File.WriteAllText(Path.Combine(src, "notes.txt"), "Hello vault\r\nZeile 2: äöüß", Encoding.UTF8);
            File.WriteAllBytes(Path.Combine(src, "empty.bin"), new byte[0]);

            var rnd = new Random(12345);
            byte[] big = new byte[200 * 1024 + 7]; // not a multiple of the AES block size
            rnd.NextBytes(big);
            Directory.CreateDirectory(Path.Combine(src, "sub", "deeper"));
            File.WriteAllBytes(Path.Combine(src, "sub", "deeper", "random.dat"), big);
            File.WriteAllText(Path.Combine(src, "sub", "Ümlaut name.txt"), "x");
            Directory.CreateDirectory(Path.Combine(src, "empty-folder"));
            return src;
        }

        private static string LockSample(out string sourceFolder)
        {
            sourceFolder = MakeSampleFolder();
            string vault = NewPath("vault") + ".vault";
            VaultCrypto.LockFolder(sourceFolder, vault, Password, true);
            return vault;
        }

        private static List<string> RelativeEntries(string root)
        {
            string full = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            var list = new List<string>();
            foreach (string d in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
            {
                list.Add("D " + Path.GetFullPath(d).Substring(full.Length));
            }
            foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                list.Add("F " + Path.GetFullPath(f).Substring(full.Length));
            }
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        private static void AssertSameTree(string expected, string actual)
        {
            List<string> a = RelativeEntries(expected);
            List<string> b = RelativeEntries(actual);
            if (!a.SequenceEqual(b))
            {
                throw new Exception("Folder listings differ.\nExpected: " + string.Join(", ", a) + "\nActual:   " + string.Join(", ", b));
            }
            foreach (string entry in a)
            {
                if (!entry.StartsWith("F ")) continue;
                string rel = entry.Substring(2);
                byte[] x = File.ReadAllBytes(Path.Combine(expected, rel));
                byte[] y = File.ReadAllBytes(Path.Combine(actual, rel));
                if (!x.SequenceEqual(y)) throw new Exception("Content differs: " + rel);
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void ExpectThrows<T>(Action action, string what) where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                return;
            }
            catch (Exception ex)
            {
                throw new Exception(what + ": expected " + typeof(T).Name + ", got " + ex.GetType().Name + " (" + ex.Message + ")");
            }
            throw new Exception(what + ": expected " + typeof(T).Name + ", but nothing was thrown");
        }

        private static string CopyWithByteFlipped(string vault, long offset)
        {
            string copy = NewPath("tampered") + ".vault";
            byte[] data = File.ReadAllBytes(vault);
            data[offset] ^= 0x01;
            File.WriteAllBytes(copy, data);
            return copy;
        }

        private static void ExpectUnlockRejected(string vault, string password, string what)
        {
            string dest = NewPath("dest");
            ExpectThrows<UnauthorizedAccessException>(() => VaultCrypto.UnlockFolder(vault, dest, password, true), what);
            Check(!Directory.Exists(dest), what + ": destination folder was left behind");
        }

        // ---------- tests ----------

        private static void RoundTrip()
        {
            string src;
            string vault = LockSample(out src);
            string dest = NewPath("dest");
            VaultCrypto.UnlockFolder(vault, dest, Password, true);
            AssertSameTree(src, dest);
        }

        private static void HeaderMagic()
        {
            string src;
            string vault = LockSample(out src);
            byte[] data = File.ReadAllBytes(vault);
            Check(Encoding.ASCII.GetString(data, 0, 5) == "K9VT1", "Header is not K9VT1");
            // 5 magic + 16 salt + 16 IV + ciphertext (multiple of 16) + 32 HMAC
            Check((data.Length - 5 - 16 - 16 - 32) % 16 == 0, "Ciphertext length is not a multiple of 16");
        }

        private static void VerifyPassword()
        {
            string src;
            string vault = LockSample(out src);
            Check(VaultCrypto.VerifyPassword(vault, Password), "Right password was rejected");
            Check(!VaultCrypto.VerifyPassword(vault, Password + "x"), "Wrong password was accepted");
            Check(!VaultCrypto.VerifyPassword(vault, ""), "Empty password was accepted");
        }

        private static void WrongPasswordUnlock()
        {
            string src;
            string vault = LockSample(out src);
            ExpectUnlockRejected(vault, "wrong password", "Wrong password");
        }

        private static void TamperCiphertext()
        {
            string src;
            string vault = LockSample(out src);
            long len = new FileInfo(vault).Length;
            ExpectUnlockRejected(CopyWithByteFlipped(vault, 37), Password, "First ciphertext byte");
            ExpectUnlockRejected(CopyWithByteFlipped(vault, len - 32 - 1), Password, "Last ciphertext byte");
        }

        private static void TamperSalt()
        {
            string src;
            string vault = LockSample(out src);
            ExpectUnlockRejected(CopyWithByteFlipped(vault, 5), Password, "Salt byte");
        }

        private static void TamperTag()
        {
            string src;
            string vault = LockSample(out src);
            long len = new FileInfo(vault).Length;
            ExpectUnlockRejected(CopyWithByteFlipped(vault, len - 1), Password, "HMAC byte");
        }

        private static void BadMagic()
        {
            string src;
            string vault = LockSample(out src);
            string copy = CopyWithByteFlipped(vault, 0);
            ExpectThrows<InvalidDataException>(() => VaultCrypto.VerifyPassword(copy, Password), "Changed magic");
        }

        private static void Truncated()
        {
            string src;
            string vault = LockSample(out src);
            string copy = NewPath("short") + ".vault";
            byte[] data = File.ReadAllBytes(vault);
            byte[] cut = new byte[40];
            Array.Copy(data, cut, cut.Length);
            File.WriteAllBytes(copy, cut);
            ExpectThrows<InvalidDataException>(() => VaultCrypto.VerifyPassword(copy, Password), "Truncated file");
        }

        private static void RandomSaltAndIv()
        {
            string src = MakeSampleFolder();
            string v1 = NewPath("v1") + ".vault";
            string v2 = NewPath("v2") + ".vault";
            VaultCrypto.LockFolder(src, v1, Password, true);
            VaultCrypto.LockFolder(src, v2, Password, true);
            byte[] a = File.ReadAllBytes(v1);
            byte[] b = File.ReadAllBytes(v2);
            Check(!a.Skip(5).Take(16).SequenceEqual(b.Skip(5).Take(16)), "Salt repeated");
            Check(!a.Skip(21).Take(16).SequenceEqual(b.Skip(21).Take(16)), "IV repeated");
        }

        private static void Reencrypt()
        {
            string src;
            string vault = LockSample(out src);
            const string newPassword = "another password 42";
            VaultCrypto.ReencryptVault(vault, Password, newPassword, true);
            Check(!VaultCrypto.VerifyPassword(vault, Password), "Old password still works");
            Check(VaultCrypto.VerifyPassword(vault, newPassword), "New password does not work");
            string dest = NewPath("dest");
            VaultCrypto.UnlockFolder(vault, dest, newPassword, true);
            AssertSameTree(src, dest);
        }

        private static void ZipSlip()
        {
            // Build a zip with an entry that points outside the target folder and encrypt it
            // with the private EncryptFileToVault, as a crafted vault file would be.
            string zip = NewPath("evil") + ".zip";
            using (var fs = File.Create(zip))
            using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                ZipArchiveEntry entry = archive.CreateEntry("../escaped.txt");
                using (var w = new StreamWriter(entry.Open()))
                {
                    w.Write("should never be written");
                }
            }

            MethodInfo encrypt = typeof(VaultCrypto).GetMethod("EncryptFileToVault", BindingFlags.NonPublic | BindingFlags.Static);
            Check(encrypt != null, "EncryptFileToVault not found (renamed?)");
            string vault = NewPath("evil") + ".vault";
            encrypt.Invoke(null, new object[] { zip, vault, Password });

            string parent = NewDir("parent");
            string dest = Path.Combine(parent, "dest");
            ExpectThrows<InvalidDataException>(() => VaultCrypto.UnlockFolder(vault, dest, Password, true), "Zip-Slip vault");
            Check(!File.Exists(Path.Combine(parent, "escaped.txt")), "File escaped the target folder");
            Check(!Directory.Exists(dest), "Destination folder was left behind");
        }

        private static void SessionSecret()
        {
            var secret = new ProtectedSessionSecret("geheim äöü");
            Check(secret.IsValid, "Secret is not valid");
            string back = secret.UseSecret<string>(s => s);
            Check(back == "geheim äöü", "Secret changed");
            secret.Dispose();
            ExpectThrows<ObjectDisposedException>(() => secret.UseSecret<string>(s => s), "Use after Dispose");
        }
    }
}
