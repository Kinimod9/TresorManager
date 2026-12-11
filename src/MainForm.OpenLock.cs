using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TresorManager
{
    public partial class MainForm
    {
        private async Task OpenOrLockSelectedAsync()
        {
            if (_isBusy) return;
            var v = GetSelectedVault();
            if (v == null) return;

            if (IsVaultOpen(v))
            {
                await LockVaultAsync(v, false, true);
            }
            else
            {
                OpenVault(v);
            }
        }

        private void OpenVault(VaultEntry v)
        {
            if (!File.Exists(v.VaultPath))
            {
                MessageBox.Show("Die verschlüsselte Tresor-Datei wurde nicht gefunden.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (Directory.Exists(v.WorkFolderPath) && VaultLockHelper.IsExplorerFolderOpen(v.WorkFolderPath))
            {
                VaultLockHelper.FocusOrOpenExplorerFolder(v.WorkFolderPath);
                _statusLabel.Text = "'" + v.Name + "' ist bereits im Explorer geöffnet.";
                RefreshList();
                return;
            }

            ProtectedSessionSecret secret = null;
            bool shredTemp = _config.Settings.SecureShredOnLock;
            string pw = ModernDialogs.PromptPassword(
                "Tresor öffnen: " + v.Name,
                "Passwort für '" + v.Name + "' eingeben:",
                false,
                this,
                _appIcon,
                (candidatePw) =>
                {
                    try
                    {
                        VaultCrypto.UnlockFolder(v.VaultPath, v.WorkFolderPath, candidatePw, shredTemp);
                        secret = new ProtectedSessionSecret(candidatePw);
                        return null;
                    }
                    catch (Exception ex)
                    {
                        return ex.Message;
                    }
                },
                "Entsperren");

            if (pw == null || secret == null)
            {
                if (secret != null) secret.Dispose();
                return;
            }

            Mutex vaultMutex = null;
            try
            {
                bool created;
                vaultMutex = new Mutex(true, v.GetMutexName(), out created);
                if (!created)
                {
                    vaultMutex.Dispose();
                    vaultMutex = null;
                }
            }
            catch { }

            _openSessions[v.VaultPath] = new OpenVaultSession
            {
                Entry = v,
                Secret = secret,
                OpenedAt = DateTime.UtcNow,
                ExplorerSeen = false,
                IsLocking = false,
                VaultMutex = vaultMutex
            };

            VaultLockHelper.FocusOrOpenExplorerFolder(v.WorkFolderPath);
            _statusLabel.Text = "'" + v.Name + "' geöffnet. Schließt sich der Explorer, wird er automatisch gesperrt.";
            RefreshList();
        }

        private async Task<bool> LockVaultAsync(VaultEntry v, bool silent, bool closeExplorerFirst)
        {
            OpenVaultSession session;
            _openSessions.TryGetValue(v.VaultPath, out session);
            if (session != null)
            {
                if (session.IsLocking) return false;
                session.IsLocking = true;
            }

            ProtectedSessionSecret tempSecret = null;
            try
            {
                ProtectedSessionSecret activeSecret = (session != null && session.Secret != null && session.Secret.IsValid)
                    ? session.Secret
                    : null;

                if (activeSecret == null)
                {
                    if (silent) return false;
                    bool hasExisting = File.Exists(v.VaultPath);
                    string manualPw = ModernDialogs.PromptPassword(
                        "Tresor sperren: " + v.Name,
                        hasExisting ? "Aktuelles Passwort zum Sperren bestätigen:" : "Neues Passwort zum Sperren festlegen:",
                        !hasExisting,
                        this,
                        _appIcon,
                        hasExisting
                            ? (Func<string, string>)((cand) =>
                            {
                                try
                                {
                                    return VaultCrypto.VerifyPassword(v.VaultPath, cand) ? null : "Falsches Passwort!";
                                }
                                catch (Exception ex)
                                {
                                    return ex.Message;
                                }
                            })
                            : null,
                        "Sperren");
                    if (manualPw == null) return false;
                    tempSecret = new ProtectedSessionSecret(manualPw);
                    activeSecret = tempSecret;
                }

                SetBusy(true, "Schließe offene Dateien & verschlüssele '" + v.Name + "'...");

                bool shred = _config.Settings.SecureShredOnLock;
                bool cleanTraces = _config.Settings.CleanTracesOnLock;

                bool deleted = await Task.Run(() =>
                {
                    if (closeExplorerFirst)
                    {
                        VaultLockHelper.CloseExplorerFolderWindows(v.WorkFolderPath);
                        Thread.Sleep(250);
                    }
                    VaultLockHelper.CloseLockingViewerApps(v.WorkFolderPath);
                    activeSecret.UseSecret(pw => VaultCrypto.LockFolder(v.WorkFolderPath, v.VaultPath, pw, shred));
                    bool delOk = VaultCrypto.TryDeleteDirectoryWithRetries(v.WorkFolderPath, shred);
                    if (cleanTraces) VaultLockHelper.CleanWindowsRecentTraces(VaultConfig.CoreRoot);
                    return delOk;
                });

                if (!deleted)
                {
                    SetBusy(false, "Gespeichert, aber Datei noch blockiert.");
                    if (!silent)
                    {
                        MessageBox.Show(
                            "Der Tresor '" + v.Name + "' wurde sicher gespeichert, aber mindestens eine Datei ist noch von einem anderen Programm (z. B. Browser) blockiert.\n\nBitte schließe das Programm und klicke erneut auf 'Jetzt sperren'.",
                            "Datei noch geöffnet",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }
                    return false;
                }

                if (session != null)
                {
                    session.Dispose();
                    _openSessions.Remove(v.VaultPath);
                }
                SetBusy(false, "'" + v.Name + "' sicher verschlüsselt und gesperrt.");
                RefreshList();
                return true;
            }
            catch (Exception ex)
            {
                SetBusy(false, "Fehler beim Sperren: " + ex.Message);
                if (!silent)
                {
                    MessageBox.Show("Fehler beim Sperren: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return false;
            }
            finally
            {
                if (tempSecret != null) tempSecret.Dispose();
                if (session != null) session.IsLocking = false;
            }
        }

        private void LockAllOpenVaultsSynchronously(bool closeExplorerFirst)
        {
            bool shred = _config.Settings.SecureShredOnLock;
            bool cleanTraces = _config.Settings.CleanTracesOnLock;
            var sessions = new List<OpenVaultSession>(_openSessions.Values);
            foreach (var s in sessions)
            {
                if (s.IsLocking || s.Secret == null || !s.Secret.IsValid) continue;
                s.IsLocking = true;
                try
                {
                    if (Directory.Exists(s.Entry.WorkFolderPath))
                    {
                        if (closeExplorerFirst)
                        {
                            VaultLockHelper.CloseExplorerFolderWindows(s.Entry.WorkFolderPath);
                            Thread.Sleep(200);
                        }
                        VaultLockHelper.CloseLockingViewerApps(s.Entry.WorkFolderPath);
                        s.Secret.UseSecret(pw => VaultCrypto.LockFolder(s.Entry.WorkFolderPath, s.Entry.VaultPath, pw, shred));
                        VaultCrypto.TryDeleteDirectoryWithRetries(s.Entry.WorkFolderPath, shred);
                        if (cleanTraces) VaultLockHelper.CleanWindowsRecentTraces(VaultConfig.CoreRoot);
                    }
                }
                catch { }
                finally
                {
                    s.Dispose();
                    _openSessions.Remove(s.Entry.VaultPath);
                }
            }
            if (!IsDisposed && IsHandleCreated)
            {
                try { BeginInvoke((Action)(() => { RefreshList(); _statusLabel.Text = "Alle offenen Tresore automatisch gesperrt."; })); } catch { }
            }
        }

        private async Task LockAllOpenVaultsAsync()
        {
            var entries = new List<VaultEntry>();
            foreach (var v in _config.Vaults)
            {
                if (IsVaultOpen(v)) entries.Add(v);
            }
            foreach (var entry in entries)
            {
                await LockVaultAsync(entry, false, true);
            }
        }

        private async void WatchTimer_Tick(object sender, EventArgs e)
        {
            if (_isBusy || _openSessions.Count == 0) return;

            // Check idle auto-lock timeout
            int idleMins = _config.Settings.IdleLockMinutes;
            if (idleMins > 0 && VaultLockHelper.GetSystemIdleTime().TotalMinutes >= idleMins)
            {
                var openEntries = new List<VaultEntry>();
                foreach (var s in _openSessions.Values)
                {
                    if (!s.IsLocking) openEntries.Add(s.Entry);
                }
                foreach (var entry in openEntries)
                {
                    await LockVaultAsync(entry, true, true);
                }
                _statusLabel.Text = "Tresor(e) nach " + idleMins + " Min. Inaktivität automatisch gesperrt.";
                return;
            }

            var keys = new List<string>(_openSessions.Keys);
            foreach (string k in keys)
            {
                OpenVaultSession s;
                if (!_openSessions.TryGetValue(k, out s) || s.IsLocking) continue;

                bool openInExplorer = VaultLockHelper.IsExplorerFolderOpen(s.Entry.WorkFolderPath);
                if (openInExplorer)
                {
                    s.ExplorerSeen = true;
                }
                else if (s.ExplorerSeen)
                {
                    await LockVaultAsync(s.Entry, false, false);
                }
            }
        }
    }
}
