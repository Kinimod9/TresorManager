using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace TresorManager
{
    public class OpenVaultSession
    {
        public VaultEntry Entry { get; set; }
        public string Password { get; set; }
        public DateTime OpenedAt { get; set; }
        public bool ExplorerSeen { get; set; }
        public bool IsLocking { get; set; }
    }

    public class MainForm : Form
    {
        private readonly VaultConfig _config;
        private readonly Icon _appIcon;
        private readonly Dictionary<string, OpenVaultSession> _openSessions = new Dictionary<string, OpenVaultSession>(StringComparer.OrdinalIgnoreCase);

        private ListView _listView;
        private Button _btnOpenLock;
        private Button _btnNew;
        private Button _btnRename;
        private Button _btnSetShortcut;
        private Button _btnChangePw;
        private Button _btnRemove;
        private Label _statusLabel;
        private System.Windows.Forms.Timer _watchTimer;

        public MainForm(Icon appIcon)
        {
            _config = VaultConfig.Load();
            _appIcon = appIcon;
            if (appIcon != null) Icon = appIcon;

            InitializeUi();
            RefreshList();

            _watchTimer = new System.Windows.Forms.Timer { Interval = 500 };
            _watchTimer.Tick += WatchTimer_Tick;
            _watchTimer.Start();

            FormClosing += MainForm_FormClosing;
        }

        private void InitializeUi()
        {
            Text = "Tresor Manager – Passwortgeschützte Ordner (AES-256)";
            Size = new Size(780, 470);
            MinimumSize = new Size(780, 390);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            BackColor = Color.FromArgb(245, 247, 250);

            Label lblHeader = new Label
            {
                Text = "Deine verschlüsselten Ordner-Tresore",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(16, 14),
                AutoSize = true
            };

            Label lblSub = new Label
            {
                Text = "Alle verschlüsselten Daten liegen geschützt im Core-Ordner. Setze beliebig Verknüpfungen für direkten Zugriff.",
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(17, 40),
                AutoSize = true
            };

            _listView = new ListView
            {
                Location = new Point(16, 68),
                Size = new Size(732, 268),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                BackColor = Color.White
            };
            _listView.Columns.Add("Name", 160);
            _listView.Columns.Add("Status", 130);
            _listView.Columns.Add("Größe", 90);
            _listView.Columns.Add("Verknüpfung (.lnk)", 335);
            _listView.SelectedIndexChanged += (s, e) => UpdateButtons();
            _listView.DoubleClick += (s, e) => OpenOrLockSelected();

            int btnY = 348;
            _btnOpenLock = new Button
            {
                Text = "Öffnen",
                Location = new Point(16, btnY),
                Size = new Size(110, 34),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnOpenLock.FlatAppearance.BorderSize = 0;
            _btnOpenLock.Click += (s, e) => OpenOrLockSelected();

            _btnNew = new Button
            {
                Text = "+ Neuer Tresor",
                Location = new Point(132, btnY),
                Size = new Size(118, 34),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _btnNew.Click += BtnNew_Click;

            _btnRename = new Button
            {
                Text = "Umbenennen",
                Location = new Point(256, btnY),
                Size = new Size(105, 34),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _btnRename.Click += BtnRename_Click;

            _btnSetShortcut = new Button
            {
                Text = "Verknüpfung setzen...",
                Location = new Point(367, btnY),
                Size = new Size(145, 34),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _btnSetShortcut.Click += BtnSetShortcut_Click;

            _btnChangePw = new Button
            {
                Text = "Passwort ändern",
                Location = new Point(518, btnY),
                Size = new Size(128, 34),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _btnChangePw.Click += BtnChangePw_Click;

            _btnRemove = new Button
            {
                Text = "Löschen",
                Location = new Point(654, btnY),
                Size = new Size(94, 34),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            _btnRemove.Click += BtnRemove_Click;

            _statusLabel = new Label
            {
                Text = "Bereit.",
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(16, 394),
                Size = new Size(732, 22),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            Controls.Add(lblHeader);
            Controls.Add(lblSub);
            Controls.Add(_listView);
            Controls.Add(_btnOpenLock);
            Controls.Add(_btnNew);
            Controls.Add(_btnRename);
            Controls.Add(_btnSetShortcut);
            Controls.Add(_btnChangePw);
            Controls.Add(_btnRemove);
            Controls.Add(_statusLabel);

            UpdateButtons();
        }

        private VaultEntry GetSelectedVault()
        {
            if (_listView.SelectedItems.Count == 0) return null;
            return _listView.SelectedItems[0].Tag as VaultEntry;
        }

        private bool IsVaultOpen(VaultEntry v)
        {
            if (v == null) return false;
            return _openSessions.ContainsKey(v.VaultPath) || Directory.Exists(v.WorkFolderPath);
        }

        private void RefreshList()
        {
            string prevSelected = GetSelectedVault() != null ? GetSelectedVault().VaultPath : null;
            _listView.BeginUpdate();
            _listView.Items.Clear();

            foreach (var v in _config.Vaults)
            {
                bool open = IsVaultOpen(v);
                string statusText = open ? "Geöffnet (entsperrt)" : (File.Exists(v.VaultPath) ? "Gesperrt" : "Fehlt");
                string sizeText = File.Exists(v.VaultPath) ? FormatSize(new FileInfo(v.VaultPath).Length) : "-";
                string shortcutText = (!string.IsNullOrEmpty(v.ShortcutPath) && File.Exists(v.ShortcutPath))
                    ? v.ShortcutPath
                    : "Keine (klicke 'Verknüpfung setzen')";

                var item = new ListViewItem(v.Name);
                item.SubItems.Add(statusText);
                item.SubItems.Add(sizeText);
                item.SubItems.Add(shortcutText);
                item.Tag = v;
                if (open)
                {
                    item.BackColor = Color.FromArgb(220, 252, 231);
                }
                _listView.Items.Add(item);

                if (prevSelected != null && string.Equals(prevSelected, v.VaultPath, StringComparison.OrdinalIgnoreCase))
                {
                    item.Selected = true;
                }
            }

            if (_listView.SelectedItems.Count == 0 && _listView.Items.Count > 0)
            {
                _listView.Items[0].Selected = true;
            }
            _listView.EndUpdate();
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            var sel = GetSelectedVault();
            bool hasSel = sel != null;
            bool isOpen = hasSel && IsVaultOpen(sel);

            _btnOpenLock.Enabled = hasSel;
            _btnOpenLock.Text = isOpen ? "Jetzt sperren" : "Öffnen";
            _btnOpenLock.BackColor = isOpen ? Color.FromArgb(217, 119, 6) : Color.FromArgb(37, 99, 235);
            _btnRename.Enabled = hasSel && File.Exists(sel.VaultPath) && !isOpen;
            _btnSetShortcut.Enabled = hasSel && File.Exists(sel.VaultPath);
            _btnChangePw.Enabled = hasSel && File.Exists(sel.VaultPath) && !isOpen;
            _btnRemove.Enabled = hasSel;
        }

        private void OpenOrLockSelected()
        {
            var v = GetSelectedVault();
            if (v == null) return;

            if (IsVaultOpen(v))
            {
                LockVault(v);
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

            string unlockedPw = null;
            string pw = PromptPassword(
                "Tresor öffnen: " + v.Name,
                "Passwort für '" + v.Name + "' eingeben:",
                false,
                this,
                _appIcon,
                (candidatePw) =>
                {
                    try
                    {
                        _statusLabel.Text = "Entschlüssele '" + v.Name + "'...";
                        Application.DoEvents();
                        VaultCrypto.UnlockFolder(v.VaultPath, v.WorkFolderPath, candidatePw);
                        unlockedPw = candidatePw;
                        return null;
                    }
                    catch (Exception ex)
                    {
                        _statusLabel.Text = "Bereit.";
                        return ex.Message;
                    }
                });

            if (pw == null || unlockedPw == null) return;

            _openSessions[v.VaultPath] = new OpenVaultSession
            {
                Entry = v,
                Password = unlockedPw,
                OpenedAt = DateTime.UtcNow,
                ExplorerSeen = false,
                IsLocking = false
            };

            Process.Start("explorer.exe", "\"" + v.WorkFolderPath + "\"");
            _statusLabel.Text = "'" + v.Name + "' geöffnet. Schließt sich der Explorer, wird er automatisch gesperrt.";
            RefreshList();
        }

        private bool LockVault(VaultEntry v)
        {
            OpenVaultSession session;
            _openSessions.TryGetValue(v.VaultPath, out session);
            if (session != null)
            {
                if (session.IsLocking) return false;
                session.IsLocking = true;
            }

            try
            {
                string pw = session != null ? session.Password : null;
                if (string.IsNullOrEmpty(pw))
                {
                    bool hasExisting = File.Exists(v.VaultPath);
                    pw = PromptPassword(
                        "Tresor sperren: " + v.Name,
                        hasExisting ? "Passwort zum Sperren eingeben:" : "Neues Passwort zum Sperren festlegen:",
                        !hasExisting,
                        this,
                        _appIcon);
                    if (pw == null) return false;
                }

                _statusLabel.Text = "Schließe offene Dateien & verschlüssele '" + v.Name + "'...";
                Application.DoEvents();

                VaultLockHelper.CloseLockingViewerApps(v.WorkFolderPath);
                VaultCrypto.LockFolder(v.WorkFolderPath, v.VaultPath, pw);

                if (!TryDeleteDirectoryWithRetries(v.WorkFolderPath))
                {
                    MessageBox.Show(
                        "Der Tresor '" + v.Name + "' wurde sicher gespeichert, aber mindestens eine Datei ist noch von einem anderen Programm (z. B. Browser) blockiert.\n\nBitte schließe das Programm und klicke erneut auf 'Jetzt sperren'.",
                        "Datei noch geöffnet",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return false;
                }

                _openSessions.Remove(v.VaultPath);
                _statusLabel.Text = "'" + v.Name + "' sicher verschlüsselt und gesperrt.";
                RefreshList();
                return true;
            }
            catch (Exception ex)
            {
                _statusLabel.Text = "Fehler beim Sperren: " + ex.Message;
                MessageBox.Show("Fehler beim Sperren: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            finally
            {
                if (session != null) session.IsLocking = false;
            }
        }

        public static bool TryDeleteDirectoryWithRetries(string dirPath)
        {
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    if (!Directory.Exists(dirPath)) return true;
                    Directory.Delete(dirPath, true);
                    return true;
                }
                catch
                {
                    if (i < 2) Thread.Sleep(500);
                }
            }
            return !Directory.Exists(dirPath);
        }

        private void WatchTimer_Tick(object sender, EventArgs e)
        {
            if (_openSessions.Count == 0) return;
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
                    LockVault(s.Entry);
                }
            }
        }

        private void BtnNew_Click(object sender, EventArgs e)
        {
            string defaultShortcutDir = GetPreferredDefaultShortcutFolder();
            using (var dlg = new NewVaultDialog(defaultShortcutDir))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string displayName = dlg.VaultName;
                string safeName = VaultConfig.SanitizeFileName(displayName);
                VaultConfig.EnsureCoreDirectories();

                string vaultPath = Path.Combine(VaultConfig.VaultsDir, safeName + ".vault");
                string workDir = Path.Combine(VaultConfig.WorkRootDir, safeName);

                if (_config.FindByName(displayName) != null || File.Exists(vaultPath) || Directory.Exists(workDir))
                {
                    MessageBox.Show("Ein Tresor mit diesem Namen existiert bereits.", "Hinweis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string pw = PromptPassword("Neuer Tresor: " + displayName, "Neues Passwort für '" + displayName + "' festlegen:", true, this, _appIcon);
                if (pw == null) return;

                try
                {
                    Directory.CreateDirectory(workDir);
                    VaultCrypto.LockFolder(workDir, vaultPath, pw);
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
                                "Tresor '" + displayName + "' wurde erstellt, aber die Verknüpfung konnte dort nicht angelegt werden (z. B. durch Windows Defender Ordner-Schutz):\n" + scEx.Message + "\n\nDu kannst die Verknüpfung über 'Verknüpfung setzen...' z. B. in 'Dateien' oder auf dem 'Desktop' ablegen und im Explorer verschieben.",
                                "Hinweis zur Verknüpfung",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
                        }
                    }

                    _config.Save();

                    _openSessions[vaultPath] = new OpenVaultSession
                    {
                        Entry = entry,
                        Password = pw,
                        OpenedAt = DateTime.UtcNow,
                        ExplorerSeen = false,
                        IsLocking = false
                    };
                    Process.Start("explorer.exe", "\"" + workDir + "\"");
                    _statusLabel.Text = "Neuer Tresor '" + displayName + "' erstellt und geöffnet.";
                    RefreshList();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Konnte Tresor nicht erstellen: " + ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnRename_Click(object sender, EventArgs e)
        {
            var v = GetSelectedVault();
            if (v == null || !File.Exists(v.VaultPath) || IsVaultOpen(v)) return;

            string newName = PromptText("Tresor umbenennen", "Neuer Name für '" + v.Name + "':", v.Name, this, _appIcon);
            if (string.IsNullOrWhiteSpace(newName)) return;
            newName = newName.Trim();

            if (string.Equals(newName, v.Name, StringComparison.Ordinal)) return;

            string safeName = VaultConfig.SanitizeFileName(newName);
            string newVaultPath = Path.Combine(VaultConfig.VaultsDir, safeName + ".vault");

            var existingEntry = _config.FindByName(newName);
            if ((existingEntry != null && existingEntry != v) ||
                (!string.Equals(v.VaultPath, newVaultPath, StringComparison.OrdinalIgnoreCase) && File.Exists(newVaultPath)))
            {
                MessageBox.Show("Ein Tresor mit diesem Namen existiert bereits.", "Hinweis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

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

        private static string PromptText(string title, string labelText, string initialValue, IWin32Window owner = null, Icon icon = null)
        {
            using (var f = new Form())
            {
                f.Text = title;
                f.Size = new Size(380, 165);
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                if (icon != null) f.Icon = icon;

                var lbl = new Label { Text = labelText, Location = new Point(14, 14), AutoSize = true };
                var tb = new TextBox { Location = new Point(14, 38), Size = new Size(334, 24), Text = initialValue ?? "" };
                f.Controls.Add(lbl);
                f.Controls.Add(tb);

                var ok = new Button { Text = "OK", Location = new Point(188, 82), Size = new Size(76, 28) };
                var cancel = new Button { Text = "Abbrechen", DialogResult = DialogResult.Cancel, Location = new Point(272, 82), Size = new Size(76, 28) };
                ok.Click += (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(tb.Text))
                    {
                        MessageBox.Show("Der Name darf nicht leer sein.", "Hinweis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    f.DialogResult = DialogResult.OK;
                    f.Close();
                };

                f.Controls.Add(ok);
                f.Controls.Add(cancel);
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                f.Shown += (s, e) => { f.Activate(); tb.Focus(); tb.SelectAll(); };

                DialogResult res = owner != null ? f.ShowDialog(owner) : f.ShowDialog();
                return res == DialogResult.OK ? tb.Text.Trim() : null;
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

        private void BtnChangePw_Click(object sender, EventArgs e)
        {
            var v = GetSelectedVault();
            if (v == null || !File.Exists(v.VaultPath) || IsVaultOpen(v)) return;

            string oldPw = PromptPassword("Passwort ändern: " + v.Name, "Aktuelles Passwort eingeben:", false, this, _appIcon);
            if (oldPw == null) return;

            string newPw = PromptPassword("Neues Passwort: " + v.Name, "Neues Passwort festlegen:", true, this, _appIcon);
            if (newPw == null) return;

            string tempDir = Path.Combine(Path.GetTempPath(), "k9vault_pw_" + Guid.NewGuid().ToString("N"));
            try
            {
                _statusLabel.Text = "Ändere Passwort für '" + v.Name + "'...";
                Application.DoEvents();
                VaultCrypto.UnlockFolder(v.VaultPath, tempDir, oldPw);
                VaultCrypto.LockFolder(tempDir, v.VaultPath, newPw);
                _statusLabel.Text = "Passwort für '" + v.Name + "' erfolgreich geändert.";
                MessageBox.Show("Passwort wurde geändert.", "Erfolg", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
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

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_openSessions.Count == 0) return;

            var res = MessageBox.Show(
                "Es sind noch " + _openSessions.Count + " Tresor(e) geöffnet.\n\nSollen alle offenen Tresore vor dem Beenden automatisch wieder verschlüsselt und gesperrt werden?",
                "Offene Tresore sperren?",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Warning);

            if (res == DialogResult.Cancel)
            {
                e.Cancel = true;
                return;
            }
            if (res == DialogResult.Yes)
            {
                var entries = new List<VaultEntry>();
                foreach (var s in _openSessions.Values) entries.Add(s.Entry);
                foreach (var entry in entries)
                {
                    if (!LockVault(entry))
                    {
                        e.Cancel = true;
                        return;
                    }
                }
            }
        }

        public static string GetPreferredDefaultShortcutFolder()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string dateien = Path.Combine(userProfile, "Dateien");
            if (Directory.Exists(dateien)) return dateien;
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        public static string PromptPassword(
            string title,
            string labelText,
            bool confirm,
            IWin32Window owner = null,
            Icon icon = null,
            Func<string, string> customValidator = null)
        {
            using (var f = new Form())
            {
                int formWidth = 440;
                int formHeight = confirm ? 335 : 265;

                f.Text = title;
                f.ClientSize = new Size(formWidth, formHeight);
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                f.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
                f.BackColor = Color.FromArgb(248, 250, 252);
                if (icon != null) f.Icon = icon;

                // 1. Dark Header Banner
                var headerPanel = new Panel
                {
                    Location = new Point(0, 0),
                    Size = new Size(formWidth, 68),
                    BackColor = Color.FromArgb(15, 23, 42)
                };

                if (icon != null)
                {
                    var pic = new PictureBox
                    {
                        Location = new Point(18, 16),
                        Size = new Size(36, 36),
                        SizeMode = PictureBoxSizeMode.Zoom,
                        BackColor = Color.Transparent
                    };
                    try { pic.Image = new Icon(icon, new Size(48, 48)).ToBitmap(); } catch { }
                    headerPanel.Controls.Add(pic);
                }

                int textLeft = icon != null ? 64 : 18;
                var lblHeaderTitle = new Label
                {
                    Text = title,
                    Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                    ForeColor = Color.White,
                    Location = new Point(textLeft, 13),
                    AutoSize = true,
                    BackColor = Color.Transparent
                };

                var lblHeaderSub = new Label
                {
                    Text = "AES-256 verschlüsselter Tresor-Ordner",
                    Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                    ForeColor = Color.FromArgb(56, 189, 248),
                    Location = new Point(textLeft + 1, 38),
                    AutoSize = true,
                    BackColor = Color.Transparent
                };

                var accentLine = new Panel
                {
                    Location = new Point(0, 66),
                    Size = new Size(formWidth, 2),
                    BackColor = Color.FromArgb(56, 189, 248)
                };

                headerPanel.Controls.Add(lblHeaderTitle);
                headerPanel.Controls.Add(lblHeaderSub);
                headerPanel.Controls.Add(accentLine);
                f.Controls.Add(headerPanel);

                // 2. Main Password Input
                var lbl1 = new Label
                {
                    Text = labelText,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(30, 41, 59),
                    Location = new Point(22, 84),
                    AutoSize = true
                };
                f.Controls.Add(lbl1);

                var boxBorder1 = new Panel
                {
                    Location = new Point(22, 108),
                    Size = new Size(396, 36),
                    BackColor = Color.FromArgb(203, 213, 225),
                    Padding = new Padding(1)
                };
                var boxInner1 = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.White
                };
                var tb1 = new TextBox
                {
                    BorderStyle = BorderStyle.None,
                    Font = new Font("Segoe UI", 11F, FontStyle.Regular),
                    Location = new Point(10, 7),
                    Size = new Size(340, 22),
                    UseSystemPasswordChar = true
                };
                var btnEye = new Button
                {
                    Text = "👁",
                    Font = new Font("Segoe UI Symbol", 9.5F, FontStyle.Regular),
                    Location = new Point(356, 2),
                    Size = new Size(36, 30),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.White,
                    ForeColor = Color.FromArgb(100, 116, 139),
                    TabStop = false,
                    Cursor = Cursors.Hand
                };
                btnEye.FlatAppearance.BorderSize = 0;

                tb1.GotFocus += (s, e) => boxBorder1.BackColor = Color.FromArgb(37, 99, 235);
                tb1.LostFocus += (s, e) => boxBorder1.BackColor = Color.FromArgb(203, 213, 225);

                boxInner1.Controls.Add(tb1);
                boxInner1.Controls.Add(btnEye);
                boxBorder1.Controls.Add(boxInner1);
                f.Controls.Add(boxBorder1);

                // 3. Optional Confirm Password Input
                TextBox tb2 = null;
                if (confirm)
                {
                    var lbl2 = new Label
                    {
                        Text = "Passwort zur Sicherheit wiederholen:",
                        Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                        ForeColor = Color.FromArgb(30, 41, 59),
                        Location = new Point(22, 154),
                        AutoSize = true
                    };
                    f.Controls.Add(lbl2);

                    var boxBorder2 = new Panel
                    {
                        Location = new Point(22, 178),
                        Size = new Size(396, 36),
                        BackColor = Color.FromArgb(203, 213, 225),
                        Padding = new Padding(1)
                    };
                    var boxInner2 = new Panel
                    {
                        Dock = DockStyle.Fill,
                        BackColor = Color.White
                    };
                    tb2 = new TextBox
                    {
                        BorderStyle = BorderStyle.None,
                        Font = new Font("Segoe UI", 11F, FontStyle.Regular),
                        Location = new Point(10, 7),
                        Size = new Size(376, 22),
                        UseSystemPasswordChar = true
                    };
                    tb2.GotFocus += (s, e) => boxBorder2.BackColor = Color.FromArgb(37, 99, 235);
                    tb2.LostFocus += (s, e) => boxBorder2.BackColor = Color.FromArgb(203, 213, 225);

                    boxInner2.Controls.Add(tb2);
                    boxBorder2.Controls.Add(boxInner2);
                    f.Controls.Add(boxBorder2);
                }

                bool showPlain = false;
                btnEye.Click += (s, e) =>
                {
                    showPlain = !showPlain;
                    tb1.UseSystemPasswordChar = !showPlain;
                    if (tb2 != null) tb2.UseSystemPasswordChar = !showPlain;
                    btnEye.ForeColor = showPlain ? Color.FromArgb(37, 99, 235) : Color.FromArgb(100, 116, 139);
                    tb1.Focus();
                };

                // 4. Inline Error Label
                int errY = confirm ? 222 : 152;
                var lblError = new Label
                {
                    Text = "",
                    Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                    ForeColor = Color.FromArgb(220, 38, 38),
                    Location = new Point(22, errY),
                    Size = new Size(396, 36),
                    Visible = false
                };
                f.Controls.Add(lblError);

                tb1.TextChanged += (s, e) => { if (lblError.Visible) lblError.Visible = false; };
                if (tb2 != null) tb2.TextChanged += (s, e) => { if (lblError.Visible) lblError.Visible = false; };

                // 5. Footer Bar & Action Buttons
                int footerH = 60;
                var footerPanel = new Panel
                {
                    Location = new Point(0, formHeight - footerH),
                    Size = new Size(formWidth, footerH),
                    BackColor = Color.FromArgb(241, 245, 249)
                };
                var footerDivider = new Panel
                {
                    Location = new Point(0, 0),
                    Size = new Size(formWidth, 1),
                    BackColor = Color.FromArgb(226, 232, 240)
                };
                footerPanel.Controls.Add(footerDivider);

                var cancel = new Button
                {
                    Text = "Abbrechen",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(206, 13),
                    Size = new Size(100, 34),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.White,
                    ForeColor = Color.FromArgb(51, 65, 85),
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                    Cursor = Cursors.Hand
                };
                cancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

                var ok = new Button
                {
                    Text = confirm ? "Speichern" : "Entsperren",
                    Location = new Point(314, 13),
                    Size = new Size(104, 34),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(37, 99, 235),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                ok.FlatAppearance.BorderSize = 0;

                ok.Click += (s, e) =>
                {
                    if (string.IsNullOrEmpty(tb1.Text))
                    {
                        lblError.Text = "Bitte gib ein Passwort ein.";
                        lblError.Visible = true;
                        tb1.Focus();
                        return;
                    }
                    if (confirm && tb1.Text != tb2.Text)
                    {
                        lblError.Text = "Die Passwörter stimmen nicht überein.";
                        lblError.Visible = true;
                        tb2.Focus();
                        tb2.SelectAll();
                        return;
                    }
                    if (customValidator != null)
                    {
                        ok.Enabled = false;
                        f.Cursor = Cursors.WaitCursor;
                        string err = null;
                        try
                        {
                            err = customValidator(tb1.Text);
                        }
                        finally
                        {
                            f.Cursor = Cursors.Default;
                            ok.Enabled = true;
                        }
                        if (!string.IsNullOrEmpty(err))
                        {
                            lblError.Text = err;
                            lblError.Visible = true;
                            tb1.Focus();
                            tb1.SelectAll();
                            return;
                        }
                    }
                    f.DialogResult = DialogResult.OK;
                    f.Close();
                };

                footerPanel.Controls.Add(cancel);
                footerPanel.Controls.Add(ok);
                f.Controls.Add(footerPanel);

                f.AcceptButton = ok;
                f.CancelButton = cancel;
                f.Shown += (s, e) => { f.Activate(); tb1.Focus(); };

                DialogResult res = owner != null ? f.ShowDialog(owner) : f.ShowDialog();
                return res == DialogResult.OK ? tb1.Text : null;
            }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
        }
    }

    public class NewVaultDialog : Form
    {
        public string VaultName { get { return _txtName.Text.Trim(); } }
        public bool CreateShortcut { get { return _chkShortcut.Checked; } }
        public string ShortcutFolder { get { return _txtDir.Text.Trim(); } }

        private TextBox _txtName;
        private CheckBox _chkShortcut;
        private TextBox _txtDir;
        private Button _btnBrowse;
        private Button _btnDesktop;
        private Button _btnDateien;

        public NewVaultDialog(string defaultShortcutDir)
        {
            Text = "Neuen Tresor erstellen";
            Size = new Size(475, 225);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            var lblName = new Label { Text = "Name des Tresors (z. B. Dokumente, Fotos):", Location = new Point(14, 14), AutoSize = true };
            _txtName = new TextBox { Location = new Point(14, 36), Size = new Size(430, 24) };

            _chkShortcut = new CheckBox
            {
                Text = "Verknüpfung (.lnk) direkt erstellen in:",
                Location = new Point(14, 72),
                AutoSize = true,
                Checked = true
            };
            _chkShortcut.CheckedChanged += (s, e) => UpdateShortcutInputs();

            _txtDir = new TextBox { Location = new Point(14, 98), Size = new Size(344, 24), Text = defaultShortcutDir };
            _btnBrowse = new Button { Text = "Wählen...", Location = new Point(366, 97), Size = new Size(78, 26) };
            _btnBrowse.Click += (s, e) =>
            {
                string picked = ExplorerFolderPicker.PickFolder(this, _txtDir.Text, "Zielordner für die Verknüpfung auswählen");
                if (!string.IsNullOrEmpty(picked)) _txtDir.Text = picked;
            };

            _btnDesktop = new Button { Text = "Desktop", Location = new Point(14, 128), Size = new Size(80, 24) };
            _btnDesktop.Click += (s, e) => _txtDir.Text = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

            _btnDateien = new Button { Text = "Dateien", Location = new Point(100, 128), Size = new Size(80, 24) };
            _btnDateien.Click += (s, e) =>
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Dateien");
                _txtDir.Text = Directory.Exists(d) ? d : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            };

            var ok = new Button { Text = "Erstellen", Location = new Point(284, 152), Size = new Size(76, 28) };
            var cancel = new Button { Text = "Abbrechen", DialogResult = DialogResult.Cancel, Location = new Point(368, 152), Size = new Size(76, 28) };
            ok.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_txtName.Text))
                {
                    MessageBox.Show("Bitte einen Namen angeben.", "Hinweis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (_chkShortcut.Checked && string.IsNullOrWhiteSpace(_txtDir.Text))
                {
                    MessageBox.Show("Bitte einen Zielordner für die Verknüpfung wählen.", "Hinweis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };

            Controls.Add(lblName);
            Controls.Add(_txtName);
            Controls.Add(_chkShortcut);
            Controls.Add(_txtDir);
            Controls.Add(_btnBrowse);
            Controls.Add(_btnDesktop);
            Controls.Add(_btnDateien);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            UpdateShortcutInputs();
        }

        private void UpdateShortcutInputs()
        {
            bool enabled = _chkShortcut.Checked;
            _txtDir.Enabled = enabled;
            _btnBrowse.Enabled = enabled;
            _btnDesktop.Enabled = enabled;
            _btnDateien.Enabled = enabled;
        }
    }

    public static class ExplorerFolderPicker
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialogRCW { }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog
        {
            [PreserveSig] int Show([In] IntPtr parent);
            void SetFileTypes();
            void SetFileTypeIndex([In] uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise();
            void Unadvise();
            void SetOptions([In] uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder([In, MarshalAs(UnmanagedType.Interface)] IShellItem psi);
            void SetFolder([In, MarshalAs(UnmanagedType.Interface)] IShellItem psi);
            void GetFolder([MarshalAs(UnmanagedType.Interface)] out IShellItem ppsi);
            void GetCurrentSelection([MarshalAs(UnmanagedType.Interface)] out IShellItem ppsi);
            void SetFileName([In, MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([In, MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([In, MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([In, MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult([MarshalAs(UnmanagedType.Interface)] out IShellItem ppsi);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler();
            void GetParent();
            void GetDisplayName([In] uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(
            [In, MarshalAs(UnmanagedType.LPWStr)] string pszPath,
            [In] IntPtr pbc,
            [In, MarshalAs(UnmanagedType.LPStruct)] Guid riid,
            [Out, MarshalAs(UnmanagedType.Interface, IidParameterIndex = 2)] out IShellItem ppv);

        public static string PickFolder(IWin32Window owner, string initialDir, string title)
        {
            IFileOpenDialog dlg = null;
            try
            {
                dlg = (IFileOpenDialog)new FileOpenDialogRCW();
                uint opts;
                dlg.GetOptions(out opts);
                // FOS_PICKFOLDERS (0x20) | FOS_FORCEFILESYSTEM (0x40) | FOS_PATHMUSTEXIST (0x800)
                dlg.SetOptions(opts | 0x20u | 0x40u | 0x800u);
                if (!string.IsNullOrEmpty(title)) dlg.SetTitle(title);

                if (!string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir))
                {
                    IShellItem dirItem;
                    Guid shellItemGuid = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                    if (SHCreateItemFromParsingName(initialDir, IntPtr.Zero, shellItemGuid, out dirItem) >= 0 && dirItem != null)
                    {
                        dlg.SetFolder(dirItem);
                    }
                }

                int hr = dlg.Show(owner != null ? owner.Handle : IntPtr.Zero);
                if (hr < 0) return null;

                IShellItem resItem;
                dlg.GetResult(out resItem);
                if (resItem == null) return null;
                string path;
                resItem.GetDisplayName(0x80058000u, out path); // SIGDN_FILESYSPATH
                return path;
            }
            catch
            {
                using (var fbd = new FolderBrowserDialog())
                {
                    fbd.Description = title ?? "Ordner wählen:";
                    fbd.SelectedPath = initialDir ?? "";
                    return (owner != null ? fbd.ShowDialog(owner) : fbd.ShowDialog()) == DialogResult.OK
                        ? fbd.SelectedPath
                        : null;
                }
            }
            finally
            {
                if (dlg != null && Marshal.IsComObject(dlg))
                {
                    Marshal.ReleaseComObject(dlg);
                }
            }
        }
    }
}
