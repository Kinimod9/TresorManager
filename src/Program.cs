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
        private readonly AppSettings _settings;
        private readonly ProtectedSessionSecret _secret;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly DateTime _startedAt;
        private bool _explorerSeen;
        private bool _isLocking;

        public DirectVaultWatcherContext(VaultEntry entry, ProtectedSessionSecret secret, AppSettings settings, Icon appIcon)
        {
            _entry = entry;
            _secret = secret;
            _settings = settings ?? new AppSettings();
            _startedAt = DateTime.UtcNow;

            _trayMenu = new ContextMenuStrip();
            var miOpen = new ToolStripMenuItem("Ordner '" + entry.Name + "' öffnen");
            miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
            miOpen.Click += (s, e) => VaultLockHelper.FocusOrOpenExplorerFolder(_entry.WorkFolderPath);

            var miLock = new ToolStripMenuItem("Jetzt sperren & verschlüsseln");
            miLock.Click += async (s, e) => await LockAndExitAsync(false, true, null);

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
            SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;

            _timer = new System.Windows.Forms.Timer { Interval = 650 };
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }

        private void SystemEvents_SessionEnding(object sender, SessionEndingEventArgs e)
        {
            LockSynchronouslyImmediate();
        }

        private void SystemEvents_SessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock && _settings.LockOnSessionLockOrSuspend)
            {
                LockSynchronouslyImmediate();
            }
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend && _settings.LockOnSessionLockOrSuspend)
            {
                LockSynchronouslyImmediate();
            }
        }

        private async void Timer_Tick(object sender, EventArgs e)
        {
            if (_isLocking) return;

            if (_settings.IdleLockMinutes > 0 && VaultLockHelper.GetSystemIdleTime().TotalMinutes >= _settings.IdleLockMinutes)
            {
                await LockAndExitAsync(false, true, "Nach " + _settings.IdleLockMinutes + " Min. Inaktivität automatisch gesperrt.");
                return;
            }

            bool open = VaultLockHelper.IsExplorerFolderOpen(_entry.WorkFolderPath);
            if (open)
            {
                _explorerSeen = true;
                return;
            }

            bool timedOutWithoutSeeing = !_explorerSeen && (DateTime.UtcNow - _startedAt).TotalSeconds >= 15;
            if (_explorerSeen || timedOutWithoutSeeing)
            {
                await LockAndExitAsync(timedOutWithoutSeeing, false, null);
            }
        }

        private async Task LockAndExitAsync(bool showManualReadyPrompt, bool closeExplorerFirst, string customReason)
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

                bool shred = _settings.SecureShredOnLock;
                bool cleanTraces = _settings.CleanTracesOnLock;

                bool deleted = await Task.Run(() =>
                {
                    if (closeExplorerFirst)
                    {
                        VaultLockHelper.CloseExplorerFolderWindows(_entry.WorkFolderPath);
                        Thread.Sleep(250);
                    }
                    VaultLockHelper.CloseLockingViewerApps(_entry.WorkFolderPath);
                    _secret.UseSecret(pw => VaultCrypto.LockFolder(_entry.WorkFolderPath, _entry.VaultPath, pw, shred));
                    bool delOk = VaultCrypto.TryDeleteDirectoryWithRetries(_entry.WorkFolderPath, shred);
                    if (cleanTraces) VaultLockHelper.CleanWindowsRecentTraces(VaultConfig.CoreRoot);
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
                else if (_settings.ShowTrayNotifications)
                {
                    string body = string.IsNullOrEmpty(customReason)
                        ? "Der Tresor '" + _entry.Name + "' wurde sicher verschlüsselt und gesperrt."
                        : ("'" + _entry.Name + "': " + customReason);
                    try
                    {
                        _trayIcon.ShowBalloonTip(2200, "Tresor sicher gesperrt", body, ToolTipIcon.Info);
                        await Task.Delay(1800);
                    }
                    catch { }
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

        private void LockSynchronouslyImmediate()
        {
            if (_isLocking) return;
            _isLocking = true;
            _timer.Stop();
            try
            {
                if (Directory.Exists(_entry.WorkFolderPath))
                {
                    VaultLockHelper.CloseExplorerFolderWindows(_entry.WorkFolderPath);
                    Thread.Sleep(200);
                    VaultLockHelper.CloseLockingViewerApps(_entry.WorkFolderPath);
                    _secret.UseSecret(pw => VaultCrypto.LockFolder(_entry.WorkFolderPath, _entry.VaultPath, pw, _settings.SecureShredOnLock));
                    VaultCrypto.TryDeleteDirectoryWithRetries(_entry.WorkFolderPath, _settings.SecureShredOnLock);
                    if (_settings.CleanTracesOnLock) VaultLockHelper.CleanWindowsRecentTraces(VaultConfig.CoreRoot);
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
            SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
            SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
            try { _secret.Dispose(); } catch { }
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
                        VaultCrypto.LockFolder(entry.WorkFolderPath, entry.VaultPath, lockPw, cfg.Settings.SecureShredOnLock);
                        bool delOk = VaultCrypto.TryDeleteDirectoryWithRetries(entry.WorkFolderPath, cfg.Settings.SecureShredOnLock);
                        if (cfg.Settings.CleanTracesOnLock) VaultLockHelper.CleanWindowsRecentTraces(VaultConfig.CoreRoot);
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

                ProtectedSessionSecret secret = null;
                bool shredTemp = cfg.Settings.SecureShredOnLock;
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
                            VaultCrypto.UnlockFolder(entry.VaultPath, entry.WorkFolderPath, candidatePw, shredTemp);
                            secret = new ProtectedSessionSecret(candidatePw);
                            return null;
                        }
                        catch (Exception ex)
                        {
                            return ex.Message;
                        }
                    },
                    "Entsperren");
                if (secret == null) return;

                VaultLockHelper.FocusOrOpenExplorerFolder(entry.WorkFolderPath);
                Application.Run(new DirectVaultWatcherContext(entry, secret, cfg.Settings, appIcon));
            }
        }
    }
}
