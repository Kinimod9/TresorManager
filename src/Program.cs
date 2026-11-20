using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace TresorManager
{
    public class DirectVaultWatcherContext : ApplicationContext
    {
        private readonly VaultEntry _entry;
        private readonly string _password;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly DateTime _startedAt;
        private bool _explorerSeen;
        private bool _isLocking;

        public DirectVaultWatcherContext(VaultEntry entry, string password)
        {
            _entry = entry;
            _password = password;
            _startedAt = DateTime.UtcNow;

            _timer = new System.Windows.Forms.Timer { Interval = 500 };
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_isLocking) return;

            bool open = VaultLockHelper.IsExplorerFolderOpen(_entry.WorkFolderPath);
            if (open)
            {
                _explorerSeen = true;
                return;
            }

            bool timedOutWithoutSeeing = !_explorerSeen && (DateTime.UtcNow - _startedAt).TotalSeconds >= 15;
            if (_explorerSeen || timedOutWithoutSeeing)
            {
                _isLocking = true;
                _timer.Stop();

                if (timedOutWithoutSeeing)
                {
                    MessageBox.Show(
                        "Der Tresor '" + _entry.Name + "' ist geöffnet.\n\nKlicke auf OK, sobald du fertig bist, um den Tresor wieder zu verschlüsseln und zu sperren.",
                        "Tresor geöffnet: " + _entry.Name,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }

                try
                {
                    VaultLockHelper.CloseLockingViewerApps(_entry.WorkFolderPath);
                    VaultCrypto.LockFolder(_entry.WorkFolderPath, _entry.VaultPath, _password);

                    if (!TresorManager.MainForm.TryDeleteDirectoryWithRetries(_entry.WorkFolderPath))
                    {
                        MessageBox.Show(
                            "Der Tresor '" + _entry.Name + "' wurde sicher gespeichert, aber mindestens eine Datei ist noch von einem anderen Programm (z. B. Browser) blockiert.\n\nBitte schließe das Programm und starte '" + _entry.Name + "' erneut zum Sperren.",
                            "Datei noch geöffnet",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Fehler beim automatischen Sperren von '" + _entry.Name + "': " + ex.Message, "Tresor Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    ExitThread();
                }
            }
        }
    }

    public static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Icon appIcon = LoadAppIcon();

            if (args != null && args.Length >= 2 && string.Equals(args[0], "--vault", StringComparison.OrdinalIgnoreCase))
            {
                RunDirectVaultMode(args[1], appIcon);
                return;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, "TresorManager_Gui_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("Tresor Manager läuft bereits.", "Tresor Manager", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.Run(new MainForm(appIcon));
            }
        }

        private static Icon LoadAppIcon()
        {
            string[] candidates = new[]
            {
                VaultConfig.IconPath,
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vault-icon.ico")
            };
            foreach (string p in candidates)
            {
                if (File.Exists(p))
                {
                    try { return new Icon(p); } catch { }
                }
            }
            return null;
        }

        private static void RunDirectVaultMode(string vaultName, Icon appIcon)
        {
            string mutexName = "TresorManager_Vault_" + VaultConfig.SanitizeFileName(vaultName).ToLowerInvariant();
            bool createdNew;
            using (var mutex = new Mutex(true, mutexName, out createdNew))
            {
                var cfg = VaultConfig.Load();
                var entry = cfg.FindByName(vaultName);

                if (entry == null || !File.Exists(entry.VaultPath))
                {
                    MessageBox.Show("Der Tresor '" + vaultName + "' wurde nicht gefunden.", "Tresor Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                if (!createdNew)
                {
                    if (Directory.Exists(entry.WorkFolderPath))
                    {
                        Process.Start("explorer.exe", "\"" + entry.WorkFolderPath + "\"");
                    }
                    return;
                }

                if (Directory.Exists(entry.WorkFolderPath))
                {
                    string lockPw = MainForm.PromptPassword(
                        "Tresor sperren: " + entry.Name,
                        "Der Tresor '" + entry.Name + "' ist noch geöffnet. Passwort zum Sperren eingeben:",
                        false,
                        null,
                        appIcon);
                    if (lockPw == null) return;

                    try
                    {
                        VaultLockHelper.CloseLockingViewerApps(entry.WorkFolderPath);
                        VaultCrypto.LockFolder(entry.WorkFolderPath, entry.VaultPath, lockPw);
                        if (!MainForm.TryDeleteDirectoryWithRetries(entry.WorkFolderPath))
                        {
                            MessageBox.Show(
                                "Der Tresor '" + entry.Name + "' wurde gespeichert, aber eine Datei ist noch geöffnet/blockiert.\nBitte schließe das Programm und starte erneut.",
                                "Datei noch geöffnet",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Fehler beim Sperren: " + ex.Message, "Tresor Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return;
                }

                string validPw = null;
                MainForm.PromptPassword(
                    "Tresor öffnen: " + entry.Name,
                    "Passwort für '" + entry.Name + "' eingeben:",
                    false,
                    null,
                    appIcon,
                    (candidatePw) =>
                    {
                        try
                        {
                            VaultCrypto.UnlockFolder(entry.VaultPath, entry.WorkFolderPath, candidatePw);
                            validPw = candidatePw;
                            return null;
                        }
                        catch (Exception ex)
                        {
                            return ex.Message;
                        }
                    });
                if (validPw == null) return;

                Process.Start("explorer.exe", "\"" + entry.WorkFolderPath + "\"");
                Application.Run(new DirectVaultWatcherContext(entry, validPw));
            }
        }
    }
}
