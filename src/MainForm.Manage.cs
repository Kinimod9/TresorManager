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
        private void BtnSettings_Click(object sender, EventArgs e)
        {
            if (_isBusy) return;
            using (var dlg = new SettingsDialog(_config.Settings, _appIcon))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _config.Save();
                    _statusLabel.Text = "Einstellungen gespeichert.";
                }
            }
        }

        private void MainForm_DragEnter(object sender, DragEventArgs e)
        {
            if (_isBusy)
            {
                e.Effect = DragDropEffects.None;
                return;
            }
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private async void MainForm_DragDrop(object sender, DragEventArgs e)
        {
            if (_isBusy || e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return;

            string first = paths[0];
            if (paths.Length == 1 && File.Exists(first) && first.EndsWith(".vault", StringComparison.OrdinalIgnoreCase))
            {
                ImportVaultFromFile(first);
                return;
            }

            if (paths.Length == 1 && Directory.Exists(first))
            {
                await CreateNewVaultAsync(first);
                return;
            }

            var sel = GetSelectedVault();
            if (sel != null && IsVaultOpen(sel) && Directory.Exists(sel.WorkFolderPath))
            {
                try
                {
                    int copied = 0;
                    foreach (string p in paths)
                    {
                        if (File.Exists(p))
                        {
                            string dest = Path.Combine(sel.WorkFolderPath, Path.GetFileName(p));
                            File.Copy(p, dest, true);
                            try { File.SetAttributes(dest, FileAttributes.Normal | FileAttributes.NotContentIndexed); } catch { }
                            copied++;
                        }
                        else if (Directory.Exists(p))
                        {
                            string dest = Path.Combine(sel.WorkFolderPath, Path.GetFileName(p.TrimEnd('\\')));
                            VaultCrypto.CopyDirectoryContents(p, dest);
                            copied++;
                        }
                    }
                    _statusLabel.Text = copied + " Element(e) in den offenen Tresor '" + sel.Name + "' kopiert.";
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Fehler beim Kopieren in den Tresor: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                MessageBox.Show(
                    "Ziehe einen kompletten Ordner hierher, um daraus einen neuen Tresor zu erstellen, oder öffne zuerst einen Tresor, um einzelne Dateien hinein zu kopieren.",
                    "Drag & Drop",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        private async void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (_isBusy) return;
            if (e.Control && e.KeyCode == Keys.N)
            {
                e.Handled = true;
                await CreateNewVaultAsync(null);
            }
            else if (e.KeyCode == Keys.F5)
            {
                e.Handled = true;
                RefreshList();
                _statusLabel.Text = "Liste aktualisiert.";
            }
            else if (e.KeyCode == Keys.Enter && _listView.Focused && GetSelectedVault() != null)
            {
                e.Handled = true;
                await OpenOrLockSelectedAsync();
            }
            else if (e.KeyCode == Keys.F2 && _btnRename.Enabled)
            {
                e.Handled = true;
                BtnRename_Click(this, EventArgs.Empty);
            }
            else if (e.KeyCode == Keys.Delete && _btnRemove.Enabled && _listView.Focused)
            {
                e.Handled = true;
                BtnRemove_Click(this, EventArgs.Empty);
            }
        }

        private async Task CreateNewVaultAsync(string prefillSourceFolder)
        {
            string defaultShortcutDir = GetPreferredDefaultShortcutFolder();
            using (var dlg = new NewVaultDialog(defaultShortcutDir, _appIcon, (name) =>
            {
                string err = VaultConfig.ValidateVaultName(name);
                if (err != null) return err;
                string safe = VaultConfig.SanitizeFileName(name);
                string vp = Path.Combine(VaultConfig.VaultsDir, safe + ".vault");
                string wd = Path.Combine(VaultConfig.WorkRootDir, safe);
                if (_config.FindByName(name) != null || File.Exists(vp) || Directory.Exists(wd))
                {
                    return "Ein Tresor mit diesem Namen existiert bereits.";
                }
                return null;
            }, prefillSourceFolder))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string displayName = dlg.VaultName;
                string safeName = VaultConfig.SanitizeFileName(displayName);
                string sourceFolder = dlg.SourceFolder;
                bool deleteSource = dlg.DeleteSourceAfterImport;
                bool shred = _config.Settings.SecureShredOnLock;

                VaultConfig.EnsureCoreDirectories();

                string vaultPath = Path.Combine(VaultConfig.VaultsDir, safeName + ".vault");
                string workDir = Path.Combine(VaultConfig.WorkRootDir, safeName);

                string pw = ModernDialogs.PromptPassword(
                    "Neuer Tresor: " + displayName,
                    "Neues Passwort für '" + displayName + "' festlegen:",
                    true,
                    this,
                    _appIcon,
                    null,
                    "Erstellen");
                if (pw == null) return;

                try
                {
                    bool hasSource = !string.IsNullOrWhiteSpace(sourceFolder) && Directory.Exists(sourceFolder);
                    SetBusy(true, hasSource
                        ? "Übernehme Dateien & verschlüssele '" + displayName + "'..."
                        : "Erstelle & verschlüssele '" + displayName + "'...");

                    bool sourceDeleteFailed = false;
                    await Task.Run(() =>
                    {
                        Directory.CreateDirectory(workDir);
                        VaultConfig.ApplyHiddenAndNoIndex(workDir, false);
                        if (hasSource)
                        {
                            VaultCrypto.CopyDirectoryContents(sourceFolder, workDir);
                        }
                        VaultCrypto.LockFolder(workDir, vaultPath, pw, shred);

                        if (hasSource)
                        {
                            // Lock immediately after importing an existing folder so data is protected right away
                            VaultCrypto.TryDeleteDirectoryWithRetries(workDir, shred);
                            if (deleteSource)
                            {
                                try
                                {
                                    VaultLockHelper.CloseExplorerFolderWindows(sourceFolder);
                                    VaultLockHelper.CloseLockingViewerApps(sourceFolder);
                                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                                        sourceFolder,
                                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                                }
                                catch
                                {
                                    sourceDeleteFailed = true;
                                }
                            }
                            if (_config.Settings.CleanTracesOnLock)
                            {
                                VaultLockHelper.CleanWindowsRecentTraces(VaultConfig.CoreRoot);
                            }
                        }
                    });

                    var entry = _config.AddOrUpdate(displayName, vaultPath, "");

                    if (dlg.CreateShortcut && !string.IsNullOrWhiteSpace(dlg.ShortcutFolder))
                    {
                        try
                        {
                            _config.CreateVaultShortcut(entry, dlg.ShortcutFolder);
                        }
                        catch (Exception scEx)
                        {
                            MessageBox.Show(
                                "Tresor '" + displayName + "' wurde erstellt, aber die Verknüpfung konnte dort nicht angelegt werden (z. B. durch Windows Defender Ordner-Schutz):\n" + scEx.Message + "\n\nDu kannst die Verknüpfung über 'Verknüpfung...' jederzeit an einem anderen Ort anlegen.",
                                "Hinweis zur Verknüpfung",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
                        }
                    }

                    _config.Save();

                    if (hasSource)
                    {
                        SetBusy(false, "Ordner erfolgreich in verschlüsselten Tresor '" + displayName + "' umgewandelt.");
                        RefreshList();
                        if (sourceDeleteFailed)
                        {
                            MessageBox.Show(
                                "Der Tresor '" + displayName + "' wurde sicher verschlüsselt, aber der Originalordner konnte nicht vollständig gelöscht werden (vermutlich ist noch eine Datei darin geöffnet).",
                                "Hinweis zum Originalordner",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);
                        }
                    }
                    else
                    {
                        Mutex vaultMutex = null;
                        try
                        {
                            bool created;
                            vaultMutex = new Mutex(true, entry.GetMutexName(), out created);
                            if (!created) { vaultMutex.Dispose(); vaultMutex = null; }
                        }
                        catch { }

                        _openSessions[vaultPath] = new OpenVaultSession
                        {
                            Entry = entry,
                            Secret = new ProtectedSessionSecret(pw),
                            OpenedAt = DateTime.UtcNow,
                            ExplorerSeen = false,
                            IsLocking = false,
                            VaultMutex = vaultMutex
                        };

                        VaultLockHelper.FocusOrOpenExplorerFolder(workDir);
                        SetBusy(false, "Neuer Tresor '" + displayName + "' erstellt und geöffnet.");
                        RefreshList();
                    }
                }
                catch (Exception ex)
                {
                    SetBusy(false, "Fehler beim Erstellen.");
                    MessageBox.Show("Konnte Tresor nicht erstellen: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnRename_Click(object sender, EventArgs e)
        {
            var v = GetSelectedVault();
            if (v == null || !File.Exists(v.VaultPath) || IsVaultOpen(v)) return;

            string newName = ModernDialogs.PromptText(
                "Tresor umbenennen",
                "Benennt die Tresor-Datei und vorhandene Verknüpfung um",
                "Neuer Name für '" + v.Name + "':",
                v.Name,
                this,
                _appIcon,
                (cand) =>
                {
                    string err = VaultConfig.ValidateVaultName(cand);
                    if (err != null) return err;
                    if (string.Equals(cand, v.Name, StringComparison.Ordinal)) return null;
                    string safe = VaultConfig.SanitizeFileName(cand);
                    string nvp = Path.Combine(VaultConfig.VaultsDir, safe + ".vault");
                    var existing = _config.FindByName(cand);
                    if ((existing != null && existing != v) ||
                        (!string.Equals(v.VaultPath, nvp, StringComparison.OrdinalIgnoreCase) && File.Exists(nvp)))
                    {
                        return "Ein Tresor mit diesem Namen existiert bereits.";
                    }
                    return null;
                });

            if (string.IsNullOrWhiteSpace(newName)) return;
            if (string.Equals(newName, v.Name, StringComparison.Ordinal)) return;

            string safeName = VaultConfig.SanitizeFileName(newName);
            string newVaultPath = Path.Combine(VaultConfig.VaultsDir, safeName + ".vault");

            try
            {
                if (!string.Equals(v.VaultPath, newVaultPath, StringComparison.OrdinalIgnoreCase))
                {
                    File.Move(v.VaultPath, newVaultPath);
                }

                string oldShortcut = v.ShortcutPath;
                v.Name = newName;
                v.VaultPath = newVaultPath;

                if (!string.IsNullOrEmpty(oldShortcut))
                {
                    string shortcutDir = Path.GetDirectoryName(oldShortcut);
                    if (File.Exists(oldShortcut))
                    {
                        try { File.Delete(oldShortcut); } catch { }
                    }
                    if (!string.IsNullOrEmpty(shortcutDir) && Directory.Exists(shortcutDir))
                    {
                        try { _config.CreateVaultShortcut(v, shortcutDir); } catch { }
                    }
                }

                _config.Save();
                _statusLabel.Text = "Tresor umbenannt in '" + newName + "'.";
                RefreshList();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Fehler beim Umbenennen: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnSetShortcut_Click(object sender, EventArgs e)
        {
            var v = GetSelectedVault();
            if (v == null) return;

            string initialDir = GetPreferredDefaultShortcutFolder();
            if (!string.IsNullOrEmpty(v.ShortcutPath))
            {
                string existingDir = Path.GetDirectoryName(v.ShortcutPath);
                if (!string.IsNullOrEmpty(existingDir) && Directory.Exists(existingDir))
                {
                    initialDir = existingDir;
                }
            }

            string pickedFolder = ExplorerFolderPicker.PickFolder(
                this,
                initialDir,
                "Zielordner für die Verknüpfung '" + v.Name + "' auswählen"
            );
            if (string.IsNullOrEmpty(pickedFolder)) return;

            try
            {
                string lnkPath = _config.CreateVaultShortcut(v, pickedFolder);
                RefreshList();
                _statusLabel.Text = "Verknüpfung erstellt: " + lnkPath;
                MessageBox.Show(
                    "Verknüpfung wurde erstellt:\n" + lnkPath + "\n\nEin Doppelklick darauf fragt nur nach dem Passwort und öffnet direkt deinen Tresor.",
                    "Verknüpfung erstellt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Die Verknüpfung konnte in diesem Ordner nicht erstellt werden (möglicherweise durch Windows Defender Überwachten Ordnerzugriff geschützt):\n" + ex.Message + "\n\nTipp: Lege die Verknüpfung in 'Dateien' oder auf dem 'Desktop' an und verschiebe sie im Explorer an dein Wunschziel.",
                    "Zugriff verweigert",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private async Task ChangePasswordAsync()
        {
            var v = GetSelectedVault();
            if (v == null || !File.Exists(v.VaultPath) || IsVaultOpen(v)) return;

            string oldPw = ModernDialogs.PromptPassword(
                "Passwort ändern: " + v.Name,
                "Aktuelles Passwort eingeben:",
                false,
                this,
                _appIcon,
                (cand) =>
                {
                    try
                    {
                        return VaultCrypto.VerifyPassword(v.VaultPath, cand) ? null : "Falsches Passwort!";
                    }
                    catch (Exception ex)
                    {
                        return ex.Message;
                    }
                },
                "Weiter →");
            if (oldPw == null) return;

            string newPw = ModernDialogs.PromptPassword(
                "Neues Passwort: " + v.Name,
                "Neues Passwort festlegen:",
                true,
                this,
                _appIcon,
                null,
                "Ändern");
            if (newPw == null) return;

            try
            {
                bool shred = _config.Settings.SecureShredOnLock;
                SetBusy(true, "Verschlüssele '" + v.Name + "' mit neuem Passwort...");
                await Task.Run(() => VaultCrypto.ReencryptVault(v.VaultPath, oldPw, newPw, shred));
                SetBusy(false, "Passwort für '" + v.Name + "' erfolgreich geändert.");
                RefreshList();
                MessageBox.Show("Das Passwort für '" + v.Name + "' wurde sicher geändert.", "Passwort geändert", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                SetBusy(false, "Fehler beim Passwortwechsel.");
                MessageBox.Show("Fehler beim Ändern des Passworts: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportSelectedVault()
        {
            var v = GetSelectedVault();
            if (v == null || !File.Exists(v.VaultPath) || IsVaultOpen(v)) return;

            using (var sfd = new SaveFileDialog())
            {
                sfd.Title = "Verschlüsseltes Backup exportieren: " + v.Name;
                sfd.Filter = "Tresor-Datei (*.vault)|*.vault";
                sfd.FileName = VaultConfig.SanitizeFileName(v.Name) + "_backup_" + DateTime.Now.ToString("yyyy-MM-dd") + ".vault";
                sfd.InitialDirectory = GetPreferredDefaultShortcutFolder();

                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    File.Copy(v.VaultPath, sfd.FileName, true);
                    _statusLabel.Text = "Verschlüsseltes Backup exportiert: " + sfd.FileName;
                    MessageBox.Show(
                        "Verschlüsseltes Backup wurde gespeichert:\n" + sfd.FileName + "\n\nDie Datei bleibt vollständig mit deinem Tresor-Passwort (AES-256) verschlüsselt.",
                        "Backup exportiert",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Fehler beim Exportieren: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void ImportVaultFromFile(string preselectedFile)
        {
            string sourceFile = preselectedFile;
            if (string.IsNullOrWhiteSpace(sourceFile))
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Title = "Verschlüsselten Tresor (.vault) importieren";
                    ofd.Filter = "Tresor-Datei (*.vault)|*.vault";
                    ofd.InitialDirectory = GetPreferredDefaultShortcutFolder();
                    if (ofd.ShowDialog(this) != DialogResult.OK) return;
                    sourceFile = ofd.FileName;
                }
            }

            if (!File.Exists(sourceFile)) return;

            string suggestedName = Path.GetFileNameWithoutExtension(sourceFile);
            string vaultName = ModernDialogs.PromptText(
                "Tresor importieren",
                "Importiert die verschlüsselte .vault-Datei in den Core-Ordner",
                "Name für den importierten Tresor:",
                suggestedName,
                this,
                _appIcon,
                (cand) =>
                {
                    string err = VaultConfig.ValidateVaultName(cand);
                    if (err != null) return err;
                    string safe = VaultConfig.SanitizeFileName(cand);
                    string dest = Path.Combine(VaultConfig.VaultsDir, safe + ".vault");
                    if (_config.FindByName(cand) != null || File.Exists(dest))
                    {
                        return "Ein Tresor mit diesem Namen existiert bereits.";
                    }
                    return null;
                });
            if (string.IsNullOrWhiteSpace(vaultName)) return;

            string verified = ModernDialogs.PromptPassword(
                "Tresor prüfen: " + vaultName,
                "Passwort der importierten Tresor-Datei eingeben:",
                false,
                this,
                _appIcon,
                (cand) =>
                {
                    try
                    {
                        return VaultCrypto.VerifyPassword(sourceFile, cand) ? null : "Falsches Passwort oder ungültige Tresor-Datei!";
                    }
                    catch (Exception ex)
                    {
                        return ex.Message;
                    }
                },
                "Importieren");
            if (verified == null) return;

            try
            {
                VaultConfig.EnsureCoreDirectories();
                string destPath = Path.Combine(VaultConfig.VaultsDir, VaultConfig.SanitizeFileName(vaultName) + ".vault");
                File.Copy(sourceFile, destPath, false);
                _config.AddOrUpdate(vaultName, destPath, "");
                _config.Save();
                RefreshList();
                _statusLabel.Text = "Tresor '" + vaultName + "' erfolgreich importiert.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Fehler beim Importieren: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnRemove_Click(object sender, EventArgs e)
        {
            var v = GetSelectedVault();
            if (v == null) return;
            if (IsVaultOpen(v))
            {
                MessageBox.Show("Bitte sperre den Tresor zuerst, bevor du ihn löschst.", "Hinweis", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var res = MessageBox.Show(
                "Soll der Tresor '" + v.Name + "' wirklich endgültig gelöscht werden?\n\nACHTUNG: Die verschlüsselte Datei im Core-Ordner (inkl. aller Inhalte darin) und die zugehörige Verknüpfung werden unwiderruflich gelöscht!",
                "Tresor endgültig löschen",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);

            if (res == DialogResult.Yes)
            {
                try
                {
                    if (File.Exists(v.VaultPath)) File.Delete(v.VaultPath);
                    if (!string.IsNullOrEmpty(v.ShortcutPath) && File.Exists(v.ShortcutPath))
                    {
                        try { File.Delete(v.ShortcutPath); } catch { }
                    }
                    _config.Remove(v);
                    _config.Save();
                    _statusLabel.Text = "Tresor '" + v.Name + "' gelöscht.";
                    RefreshList();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Fehler beim Löschen: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
