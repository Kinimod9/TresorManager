using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace TresorManager
{
    public class AppSettings
    {
        public bool LockOnSessionLockOrSuspend { get; set; }
        public int IdleLockMinutes { get; set; }
        public bool CleanTracesOnLock { get; set; }
        public bool SecureShredOnLock { get; set; }
        public bool ShowTrayNotifications { get; set; }

        public AppSettings()
        {
            LockOnSessionLockOrSuspend = true;
            IdleLockMinutes = 0;
            CleanTracesOnLock = true;
            SecureShredOnLock = true;
            ShowTrayNotifications = true;
        }
    }

    public class VaultEntry
    {
        public string Name { get; set; }
        public string VaultPath { get; set; }
        public string ShortcutPath { get; set; }

        public string WorkFolderPath
        {
            get
            {
                string stem = Path.GetFileNameWithoutExtension(VaultPath);
                return Path.Combine(VaultConfig.WorkRootDir, stem);
            }
        }

        public string GetMutexName()
        {
            string stem = Path.GetFileNameWithoutExtension(VaultPath);
            return "TresorManager_Vault_" + VaultConfig.SanitizeFileName(stem).ToLowerInvariant();
        }
    }

    public class VaultConfig
    {
        private static readonly HashSet<string> ReservedDeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        public static string CoreRoot
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".tresor-core"
                );
            }
        }

        public static string VaultsDir
        {
            get { return Path.Combine(CoreRoot, "vaults"); }
        }

        public static string WorkRootDir
        {
            get { return Path.Combine(CoreRoot, "work"); }
        }

        public static string IconPath
        {
            get { return Path.Combine(CoreRoot, "vault-icon.ico"); }
        }

        public static string CoreExePath
        {
            get { return Path.Combine(CoreRoot, "TresorManager.exe"); }
        }

        public AppSettings Settings { get; set; }
        public List<VaultEntry> Vaults { get; set; }

        public VaultConfig()
        {
            Settings = new AppSettings();
            Vaults = new List<VaultEntry>();
        }

        public static void EnsureCoreDirectories()
        {
            Directory.CreateDirectory(CoreRoot);
            Directory.CreateDirectory(VaultsDir);
            Directory.CreateDirectory(WorkRootDir);

            ApplyHiddenAndNoIndex(CoreRoot, true);
            ApplyHiddenAndNoIndex(VaultsDir, false);
            ApplyHiddenAndNoIndex(WorkRootDir, false);

            try
            {
                string currentExe = Application.ExecutablePath;
                if (!string.IsNullOrEmpty(currentExe) &&
                    File.Exists(currentExe) &&
                    !string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(CoreExePath), StringComparison.OrdinalIgnoreCase))
                {
                    bool shouldCopy = !File.Exists(CoreExePath) ||
                                      File.GetLastWriteTimeUtc(currentExe) > File.GetLastWriteTimeUtc(CoreExePath);
                    if (shouldCopy)
                    {
                        File.Copy(currentExe, CoreExePath, true);
                    }

                    string siblingIco = Path.Combine(Path.GetDirectoryName(currentExe), "vault-icon.ico");
                    if (File.Exists(siblingIco) && !File.Exists(IconPath))
                    {
                        File.Copy(siblingIco, IconPath, true);
                    }
                }
            }
            catch { }
        }

        public static void ApplyHiddenAndNoIndex(string dirPath, bool setHidden)
        {
            try
            {
                if (!Directory.Exists(dirPath)) return;
                var di = new DirectoryInfo(dirPath);
                FileAttributes attrs = di.Attributes | FileAttributes.NotContentIndexed;
                if (setHidden) attrs |= FileAttributes.Hidden;
                if (di.Attributes != attrs)
                {
                    di.Attributes = attrs;
                }
            }
            catch { }
        }

        public static string GetConfigPath()
        {
            return Path.Combine(CoreRoot, "tresore.json");
        }

        public static VaultConfig Load()
        {
            EnsureCoreDirectories();
            var cfg = new VaultConfig();
            string path = GetConfigPath();

            if (File.Exists(path))
            {
                try
                {
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    string curName = null;
                    string curVaultPath = null;
                    string curShortcutPath = "";
                    foreach (string raw in lines)
                    {
                        string line = raw.Trim().TrimEnd(',');
                        if (line == "}")
                        {
                            if (!string.IsNullOrEmpty(curVaultPath))
                            {
                                cfg.AddOrUpdate(
                                    string.IsNullOrEmpty(curName) ? Path.GetFileNameWithoutExtension(curVaultPath) : curName,
                                    curVaultPath,
                                    curShortcutPath
                                );
                            }
                            curName = null;
                            curVaultPath = null;
                            curShortcutPath = "";
                        }
                        else if (line.StartsWith("\"Name\""))
                        {
                            curName = ExtractValue(line);
                        }
                        else if (line.StartsWith("\"VaultPath\""))
                        {
                            curVaultPath = ExtractValue(line);
                        }
                        else if (line.StartsWith("\"ShortcutPath\""))
                        {
                            curShortcutPath = ExtractValue(line);
                        }
                        else if (line.StartsWith("\"LockOnSessionLockOrSuspend\""))
                        {
                            bool b;
                            if (bool.TryParse(ExtractRawValue(line), out b)) cfg.Settings.LockOnSessionLockOrSuspend = b;
                        }
                        else if (line.StartsWith("\"IdleLockMinutes\""))
                        {
                            int n;
                            if (int.TryParse(ExtractRawValue(line), out n) && n >= 0) cfg.Settings.IdleLockMinutes = n;
                        }
                        else if (line.StartsWith("\"CleanTracesOnLock\""))
                        {
                            bool b;
                            if (bool.TryParse(ExtractRawValue(line), out b)) cfg.Settings.CleanTracesOnLock = b;
                        }
                        else if (line.StartsWith("\"SecureShredOnLock\""))
                        {
                            bool b;
                            if (bool.TryParse(ExtractRawValue(line), out b)) cfg.Settings.SecureShredOnLock = b;
                        }
                        else if (line.StartsWith("\"ShowTrayNotifications\""))
                        {
                            bool b;
                            if (bool.TryParse(ExtractRawValue(line), out b)) cfg.Settings.ShowTrayNotifications = b;
                        }
                    }
                }
                catch { }
            }

            DiscoverInDir(cfg, VaultsDir);
            cfg.Vaults.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            cfg.Save();
            return cfg;
        }

        private static void DiscoverInDir(VaultConfig cfg, string dir)
        {
            if (!Directory.Exists(dir)) return;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.vault"))
                {
                    cfg.AddOrUpdate(Path.GetFileNameWithoutExtension(f), f, null);
                }
            }
            catch { }
        }

        public VaultEntry FindByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string trimmed = name.Trim();
            foreach (var v in Vaults)
            {
                if (string.Equals(v.Name, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return v;
                }
            }
            return null;
        }

        public VaultEntry AddOrUpdate(string name, string vaultPath, string shortcutPath)
        {
            string full = Path.GetFullPath(vaultPath);
            foreach (var v in Vaults)
            {
                if (string.Equals(Path.GetFullPath(v.VaultPath), full, StringComparison.OrdinalIgnoreCase))
                {
                    v.Name = name;
                    if (shortcutPath != null) v.ShortcutPath = shortcutPath;
                    return v;
                }
            }
            var entry = new VaultEntry
            {
                Name = name,
                VaultPath = full,
                ShortcutPath = shortcutPath ?? ""
            };
            Vaults.Add(entry);
            return entry;
        }

        public string CreateVaultShortcut(VaultEntry entry, string targetFolder)
        {
            if (entry == null) throw new ArgumentNullException("entry");
            if (string.IsNullOrWhiteSpace(targetFolder)) throw new ArgumentNullException("targetFolder");

            string safeName = SanitizeFileName(entry.Name);
            string lnkPath = Path.Combine(targetFolder, safeName + ".lnk");
            return CreateVaultShortcutAtPath(entry, lnkPath);
        }

        public string CreateVaultShortcutAtPath(VaultEntry entry, string lnkPath)
        {
            if (entry == null) throw new ArgumentNullException("entry");
            if (string.IsNullOrWhiteSpace(lnkPath)) throw new ArgumentNullException("lnkPath");

            if (!lnkPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                lnkPath += ".lnk";
            }

            EnsureCoreDirectories();
            string targetFolder = Path.GetDirectoryName(lnkPath);
            if (!string.IsNullOrEmpty(targetFolder) && !Directory.Exists(targetFolder))
            {
                Directory.CreateDirectory(targetFolder);
            }

            string targetExe = File.Exists(CoreExePath) ? CoreExePath : Application.ExecutablePath;
            string iconLoc = (File.Exists(IconPath) ? IconPath : targetExe) + ",0";

            CreateShortcutInternal(
                lnkPath,
                targetExe,
                "--vault \"" + entry.Name.Replace("\"", "") + "\"",
                CoreRoot,
                iconLoc,
                "Passwortgeschützter Ordner: " + entry.Name
            );

            entry.ShortcutPath = lnkPath;
            Save();
            return lnkPath;
        }

        public static string CreateStartMenuShortcut()
        {
            EnsureCoreDirectories();
            string programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string lnkPath = Path.Combine(programsDir, "Tresor Manager.lnk");
            string targetExe = File.Exists(CoreExePath) ? CoreExePath : Application.ExecutablePath;
            string iconLoc = (File.Exists(IconPath) ? IconPath : targetExe) + ",0";

            CreateShortcutInternal(
                lnkPath,
                targetExe,
                "",
                CoreRoot,
                iconLoc,
                "Tresor Manager – Passwortgeschützte Ordner (AES-256)"
            );
            return lnkPath;
        }

        private static void CreateShortcutInternal(string lnkPath, string targetExe, string arguments, string workingDir, string iconLoc, string description)
        {
            Type wshType = Type.GetTypeFromProgID("WScript.Shell");
            if (wshType == null)
            {
                throw new InvalidOperationException("WScript.Shell COM-Objekt nicht verfügbar.");
            }

            object wsh = null;
            object scObj = null;
            try
            {
                wsh = Activator.CreateInstance(wshType);
                dynamic dynWsh = wsh;
                scObj = dynWsh.CreateShortcut(lnkPath);
                dynamic sc = scObj;
                sc.TargetPath = targetExe;
                sc.Arguments = arguments;
                sc.WorkingDirectory = workingDir;
                sc.IconLocation = iconLoc;
                sc.Description = description;
                sc.Save();
            }
            finally
            {
                if (scObj != null && Marshal.IsComObject(scObj)) Marshal.ReleaseComObject(scObj);
                if (wsh != null && Marshal.IsComObject(wsh)) Marshal.ReleaseComObject(wsh);
            }
        }

        public void Remove(VaultEntry entry)
        {
            Vaults.Remove(entry);
        }

        public void Save()
        {
            try
            {
                EnsureCoreDirectories();
                var s = Settings ?? new AppSettings();
                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine("  \"Settings\": {");
                sb.AppendLine("    \"LockOnSessionLockOrSuspend\": " + (s.LockOnSessionLockOrSuspend ? "true" : "false") + ",");
                sb.AppendLine("    \"IdleLockMinutes\": " + s.IdleLockMinutes + ",");
                sb.AppendLine("    \"CleanTracesOnLock\": " + (s.CleanTracesOnLock ? "true" : "false") + ",");
                sb.AppendLine("    \"SecureShredOnLock\": " + (s.SecureShredOnLock ? "true" : "false") + ",");
                sb.AppendLine("    \"ShowTrayNotifications\": " + (s.ShowTrayNotifications ? "true" : "false"));
                sb.AppendLine("  },");
                sb.AppendLine("  \"Vaults\": [");
                for (int i = 0; i < Vaults.Count; i++)
                {
                    var v = Vaults[i];
                    string comma = (i < Vaults.Count - 1) ? "," : "";
                    sb.AppendLine("    {");
                    sb.AppendLine("      \"Name\": \"" + EscapeJson(v.Name) + "\",");
                    sb.AppendLine("      \"VaultPath\": \"" + EscapeJson(v.VaultPath) + "\",");
                    sb.AppendLine("      \"ShortcutPath\": \"" + EscapeJson(v.ShortcutPath ?? "") + "\"");
                    sb.AppendLine("    }" + comma);
                }
                sb.AppendLine("  ]");
                sb.AppendLine("}");
                File.WriteAllText(GetConfigPath(), sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        public static string ValidateVaultName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "Bitte gib einen Namen ein.";
            }
            string trimmed = name.Trim();
            if (trimmed == "." || trimmed == "..")
            {
                return "Ungültiger Ordnername.";
            }
            if (trimmed.Length > 80)
            {
                return "Der Name darf maximal 80 Zeichen lang sein.";
            }
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                if (trimmed.IndexOf(c) >= 0)
                {
                    return "Der Name enthält ungültige Zeichen (\\ / : * ? \" < > |).";
                }
            }
            if (ReservedDeviceNames.Contains(trimmed))
            {
                return "'" + trimmed + "' ist ein reservierter Windows-Name.";
            }
            return null;
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Tresor";
            string cleaned = name.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                cleaned = cleaned.Replace(c, '_');
            }
            cleaned = cleaned.Trim().TrimEnd('.');
            if (string.IsNullOrEmpty(cleaned) || ReservedDeviceNames.Contains(cleaned))
            {
                cleaned = "Tresor_" + cleaned;
            }
            return cleaned;
        }

        private static string ExtractRawValue(string line)
        {
            int idx = line.IndexOf(':');
            if (idx < 0) return "";
            return line.Substring(idx + 1).Trim().Trim('"');
        }

        private static string ExtractValue(string line)
        {
            int idx = line.IndexOf(':');
            if (idx < 0) return "";
            string v = line.Substring(idx + 1).Trim();
            if (v.StartsWith("\"") && v.EndsWith("\"") && v.Length >= 2)
            {
                v = v.Substring(1, v.Length - 2);
            }
            return v.Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
