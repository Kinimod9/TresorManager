using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TresorManager
{
    public class DirectVaultWatcherContext : ApplicationContext
    {
        private readonly VaultEntry _entry;
        private readonly string _password;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly DateTime _startedAt;
        private bool _explorerSeen;
        private bool _isLocking;

        public DirectVaultWatcherContext(VaultEntry entry, string password, Icon appIcon)
        {
            _entry = entry;
            _password = password;
            _startedAt = DateTime.UtcNow;

            _trayMenu = new ContextMenuStrip();
            var miOpen = new ToolStripMenuItem("Ordner '" + entry.Name + "' öffnen");
            miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
            miOpen.Click += (s, e) => VaultLockHelper.FocusOrOpenExplorerFolder(_entry.WorkFolderPath);

            var miLock = new ToolStripMenuItem("Jetzt sperren & verschlüsseln");
            miLock.Click += async (s, e) => await LockAndExitAsync(false);

            _trayMenu.Items.Add(miOpen);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(miLock);

            string tipText = "Tresor '" + entry.Name + "' geöffnet (schließt automatisch mit Explorer)";
            if (tipText.Length > 63) tipText = tipText.Substring(0, 60) + "...";

            _trayIcon = new NotifyIcon
            {
                Icon = appIcon ?? SystemIcons.Shield,
                Text = tipText,
                ContextMenuStrip = _trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => VaultLockHelper.FocusOrOpenExplorerFolder(_entry.WorkFolderPath);

            SystemEvents.SessionEnding += SystemEvents_SessionEnding;

            _timer = new System.Windows.Forms.Timer { Interval = 650 };
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }

        private void SystemEvents_SessionEnding(object sender, SessionEndingEventArgs e)
        {
            LockSynchronouslyOnShutdown();
        }

        private async void Timer_Tick(object sender, EventArgs e)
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
                await LockAndExitAsync(timedOutWithoutSeeing);
            }
        }

        private async Task LockAndExitAsync(bool showManualReadyPrompt)
        {
            if (_isLocking) return;
            _isLocking = true;
            _timer.Stop();

            if (showManualReadyPrompt)
            {
                MessageBox.Show(
                    "Der Tresor '" + _entry.Name + "' ist geöffnet.\n\nKlicke auf OK, sobald du fertig bist, um den Tresor wieder zu verschlüsseln und zu sperren.",
                    "Tresor geöffnet: " + _entry.Name,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            try
            {
                _trayIcon.Text = "Verschlüssele '" + (_entry.Name.Length > 35 ? _entry.Name.Substring(0, 35) : _entry.Name) + "'...";

                bool deleted = await Task.Run(() =>
                {
                    VaultLockHelper.CloseLockingViewerApps(_entry.WorkFolderPath);
                    VaultCrypto.LockFolder(_entry.WorkFolderPath, _entry.VaultPath, _password);
                    bool delOk = VaultCrypto.TryDeleteDirectoryWithRetries(_entry.WorkFolderPath);
                    VaultLockHelper.CleanWindowsRecentTraces(VaultConfig.CoreRoot);
                    return delOk;
                });

                if (!deleted)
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
                CleanupAndExit();
            }
        }

        private void LockSynchronouslyOnShutdown()
        {
            if (_isLocking) return;
            _isLocking = true;
            _timer.Stop();
            try
            {
                if (Directory.Exists(_entry.WorkFolderPath))
                {
                    VaultLockHelper.CloseLockingViewerApps(_entry.WorkFolderPath);
                    VaultCrypto.LockFolder(_entry.WorkFolderPath, _entry.VaultPath, _password);
                    VaultCrypto.TryDeleteDirectoryWithRetries(_entry.WorkFolderPath);
                    VaultLockHelper.CleanWindowsRecentTraces(VaultConfig.CoreRoot);
                }
            }
            catch { }
            finally
            {
                CleanupAndExit();
            }
        }

        private void CleanupAndExit()
        {
            SystemEvents.SessionEnding -= SystemEvents_SessionEnding;
            try { _timer.Dispose(); } catch { }
            try { _trayIcon.Visible = false; _trayIcon.Dispose(); } catch { }
            try { _trayMenu.Dispose(); } catch { }
            ExitThread();
        }
    }

    public static class Program
    {
        [DllImport("user32.dll")]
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
                    if (!VaultLockHelper.BringExistingWindowToFront("Tresor Manager"))
                    {
                        MessageBox.Show("Tresor Manager läuft bereits.", "Tresor Manager", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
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
            try
            {
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
            return null;
        }

        private static void RunDirectVaultMode(string vaultName, Icon appIcon)
        {
            var cfg = VaultConfig.Load();
            var entry = cfg.FindByName(vaultName);

            if (entry == null || !File.Exists(entry.VaultPath))
            {
                MessageBox.Show("Der Tresor '" + vaultName + "' wurde nicht gefunden.", "Tresor Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string mutexName = entry.GetMutexName();
            bool createdNew;
            using (var mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    if (Directory.Exists(entry.WorkFolderPath))
                    {
                        VaultLockHelper.FocusOrOpenExplorerFolder(entry.WorkFolderPath);
                    }
                    return;
                }

                // If folder already exists on disk (e.g. left open after crash/reboot)
                if (Directory.Exists(entry.WorkFolderPath))
                {
                    if (VaultLockHelper.IsExplorerFolderOpen(entry.WorkFolderPath))
                    {
                        VaultLockHelper.FocusOrOpenExplorerFolder(entry.WorkFolderPath);
                        return;
                    }

                    string lockPw = ModernDialogs.PromptPassword(
                        "Tresor sperren: " + entry.Name,
                        "Der Tresor '" + entry.Name + "' war noch geöffnet. Passwort zum Sperren bestätigen:",
                        false,
                        null,
                        appIcon,
                        (cand) =>
                        {
                            try
                            {
                                return VaultCrypto.VerifyPassword(entry.VaultPath, cand) ? null : "Falsches Passwort!";
                            }
                            catch (Exception ex)
                            {
                                return ex.Message;
                            }
                        },
                        "Sperren");
                    if (lockPw == null) return;

                    try
                    {
                        VaultLockHelper.CloseLockingViewerApps(entry.WorkFolderPath);
                        VaultCrypto.LockFolder(entry.WorkFolderPath, entry.VaultPath, lockPw);
                        bool delOk = VaultCrypto.TryDeleteDirectoryWithRetries(entry.WorkFolderPath);
                        VaultLockHelper.CleanWindowsRecentTraces(VaultConfig.CoreRoot);
                        if (!delOk)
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
                ModernDialogs.PromptPassword(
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
                    },
                    "Entsperren");
                if (validPw == null) return;

                VaultLockHelper.FocusOrOpenExplorerFolder(entry.WorkFolderPath);
                Application.Run(new DirectVaultWatcherContext(entry, validPw, appIcon));
            }
        }
    }
}
