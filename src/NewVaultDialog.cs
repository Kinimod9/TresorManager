using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TresorManager
{
    public class NewVaultDialog : Form
    {
        public string VaultName { get { return _txtName.Text.Trim(); } }
        public bool CreateShortcut { get { return _chkShortcut.Checked; } }
        public string ShortcutFolder { get { return _txtDir.Text.Trim(); } }
        public string SourceFolder { get { return _txtSource.Text.Trim(); } }
        public bool DeleteSourceAfterImport { get { return !string.IsNullOrWhiteSpace(_txtSource.Text) && _chkDeleteSource.Checked; } }

        private TextBox _txtName;
        private CheckBox _chkShortcut;
        private TextBox _txtDir;
        private Button _btnBrowse;
        private Button _btnDateien;
        private Button _btnDesktop;
        private Button _btnDocs;
        private TextBox _txtSource;
        private Button _btnBrowseSource;
        private CheckBox _chkDeleteSource;
        private Label _lblError;
        private Bitmap _headerBmp;

        public NewVaultDialog(string defaultShortcutDir, Icon icon = null, Func<string, string> nameValidator = null, string prefillSourceFolder = null)
        {
            int formWidth = 510;
            int formHeight = 456;

            Text = "Neuen Tresor erstellen";
            ClientSize = new Size(formWidth, formHeight);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            BackColor = UiTheme.Surface;
            if (icon != null) Icon = icon;

            var header = UiTheme.CreateHeaderBanner(formWidth, 68, "Neuen Tresor erstellen", "Wird AES-256 verschlüsselt im versteckten Core-Ordner gespeichert", icon, out _headerBmp);
            Controls.Add(header);

            var lblName = new Label
            {
                Text = "Name des Tresors (z. B. Dokumente, Fotos, Privat):",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = UiTheme.TextMain,
                Location = new Point(22, 82),
                AutoSize = true
            };
            Controls.Add(lblName);

            Button dummy1;
            var nameBox = UiTheme.CreateFramedInput(22, 106, formWidth - 44, out _txtName, false, out dummy1);
            if (!string.IsNullOrWhiteSpace(prefillSourceFolder) && Directory.Exists(prefillSourceFolder))
            {
                _txtName.Text = Path.GetFileName(prefillSourceFolder.TrimEnd('\\'));
            }
            Controls.Add(nameBox);

            // Optional source folder import
            var lblSource = new Label
            {
                Text = "Bestehenden Ordner übernehmen (optional):",
                Font = new Font("Segoe UI", 9.3F, FontStyle.Bold),
                ForeColor = UiTheme.TextSecondary,
                Location = new Point(22, 152),
                AutoSize = true
            };
            Controls.Add(lblSource);

            Button dummySrc;
            var srcBox = UiTheme.CreateFramedInput(22, 176, formWidth - 134, out _txtSource, false, out dummySrc);
            if (!string.IsNullOrWhiteSpace(prefillSourceFolder) && Directory.Exists(prefillSourceFolder))
            {
                _txtSource.Text = prefillSourceFolder;
            }
            Controls.Add(srcBox);

            _btnBrowseSource = new Button
            {
                Text = "Wählen...",
                Location = new Point(formWidth - 104, 176),
                Size = new Size(82, 36)
            };
            UiTheme.StyleSecondaryButton(_btnBrowseSource);
            _btnBrowseSource.Click += (s, e) =>
            {
                string picked = ExplorerFolderPicker.PickFolder(this, _txtSource.Text, "Vorhandenen Ordner zum Verschlüsseln auswählen");
                if (!string.IsNullOrEmpty(picked))
                {
                    _txtSource.Text = picked;
                    if (string.IsNullOrWhiteSpace(_txtName.Text))
                    {
                        _txtName.Text = Path.GetFileName(picked.TrimEnd('\\'));
                    }
                }
            };
            Controls.Add(_btnBrowseSource);

            _chkDeleteSource = new CheckBox
            {
                Text = "Originalordner nach erfolgreichem Verschlüsseln in den Papierkorb verschieben",
                Font = new Font("Segoe UI", 8.6F, FontStyle.Regular),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(22, 218),
                AutoSize = true,
                Checked = false
            };
            Controls.Add(_chkDeleteSource);
            _txtSource.TextChanged += (s, e) => UpdateSourceInputs();

            // Shortcut section
            _chkShortcut = new CheckBox
            {
                Text = "Verknüpfung (.lnk) direkt erstellen in:",
                Font = new Font("Segoe UI", 9.3F, FontStyle.Bold),
                ForeColor = UiTheme.TextSecondary,
                Location = new Point(22, 252),
                AutoSize = true,
                Checked = true
            };
            _chkShortcut.CheckedChanged += (s, e) => UpdateShortcutInputs();
            Controls.Add(_chkShortcut);

            Button dummy2;
            var dirBox = UiTheme.CreateFramedInput(22, 278, formWidth - 134, out _txtDir, false, out dummy2);
            _txtDir.Text = defaultShortcutDir;
            Controls.Add(dirBox);

            _btnBrowse = new Button
            {
                Text = "Wählen...",
                Location = new Point(formWidth - 104, 278),
                Size = new Size(82, 36)
            };
            UiTheme.StyleSecondaryButton(_btnBrowse);
            _btnBrowse.Click += (s, e) =>
            {
                string picked = ExplorerFolderPicker.PickFolder(this, _txtDir.Text, "Zielordner für die Verknüpfung auswählen");
                if (!string.IsNullOrEmpty(picked)) _txtDir.Text = picked;
            };
            Controls.Add(_btnBrowse);

            _btnDateien = CreateQuickButton("Dateien", 22, 320);
            _btnDateien.Click += (s, e) =>
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Dateien");
                _txtDir.Text = Directory.Exists(d) ? d : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            };

            _btnDesktop = CreateQuickButton("Desktop", 110, 320);
            _btnDesktop.Click += (s, e) => _txtDir.Text = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

            _btnDocs = CreateQuickButton("Dokumente", 198, 320);
            _btnDocs.Click += (s, e) => _txtDir.Text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

            Controls.Add(_btnDateien);
            Controls.Add(_btnDesktop);
            Controls.Add(_btnDocs);

            _lblError = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Regular),
                ForeColor = UiTheme.Danger,
                Location = new Point(22, 360),
                Size = new Size(formWidth - 44, 24),
                Visible = false
            };
            Controls.Add(_lblError);

            _txtName.TextChanged += (s, e) => { if (_lblError.Visible) _lblError.Visible = false; };
            _txtDir.TextChanged += (s, e) => { if (_lblError.Visible) _lblError.Visible = false; };
            _txtSource.TextChanged += (s, e) => { if (_lblError.Visible) _lblError.Visible = false; };

            int footerH = 60;
            var footer = new Panel
            {
                Location = new Point(0, formHeight - footerH),
                Size = new Size(formWidth, footerH),
                BackColor = UiTheme.FooterBg
            };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiTheme.Divider });

            var cancel = new Button
            {
                Text = "Abbrechen",
                DialogResult = DialogResult.Cancel,
                Location = new Point(formWidth - 234, 13),
                Size = new Size(100, 34)
            };
            UiTheme.StyleSecondaryButton(cancel);

            var ok = new Button
            {
                Text = "Weiter →",
                Location = new Point(formWidth - 126, 13),
                Size = new Size(106, 34)
            };
            UiTheme.StylePrimaryButton(ok);

            ok.Click += (s, e) =>
            {
                string val = VaultName;
                string err = nameValidator != null ? nameValidator(val) : VaultConfig.ValidateVaultName(val);
                if (!string.IsNullOrEmpty(err))
                {
                    _lblError.Text = err;
                    _lblError.Visible = true;
                    _txtName.Focus();
                    return;
                }
                if (!string.IsNullOrWhiteSpace(_txtSource.Text) && !Directory.Exists(_txtSource.Text.Trim()))
                {
                    _lblError.Text = "Der gewählte Quellordner existiert nicht.";
                    _lblError.Visible = true;
                    _txtSource.Focus();
                    return;
                }
                if (_chkShortcut.Checked && string.IsNullOrWhiteSpace(_txtDir.Text))
                {
                    _lblError.Text = "Bitte einen Zielordner für die Verknüpfung wählen.";
                    _lblError.Visible = true;
                    _txtDir.Focus();
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };

            footer.Controls.Add(cancel);
            footer.Controls.Add(ok);
            Controls.Add(footer);

            AcceptButton = ok;
            CancelButton = cancel;
            Shown += (s, e) => { Activate(); _txtName.Focus(); if (_txtName.Text.Length > 0) _txtName.SelectAll(); };
            UpdateShortcutInputs();
            UpdateSourceInputs();
        }

        private static Button CreateQuickButton(string text, int x, int y)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(82, 26)
            };
            UiTheme.StyleSecondaryButton(btn);
            btn.Font = new Font("Segoe UI", 8.4F, FontStyle.Regular);
            return btn;
        }

        private void UpdateShortcutInputs()
        {
            bool enabled = _chkShortcut.Checked;
            _txtDir.Enabled = enabled;
            _btnBrowse.Enabled = enabled;
            _btnDateien.Enabled = enabled;
            _btnDesktop.Enabled = enabled;
            _btnDocs.Enabled = enabled;
        }

        private void UpdateSourceInputs()
        {
            bool hasSrc = !string.IsNullOrWhiteSpace(_txtSource.Text);
            _chkDeleteSource.Enabled = hasSrc;
            if (!hasSrc) _chkDeleteSource.Checked = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _headerBmp != null)
            {
                _headerBmp.Dispose();
                _headerBmp = null;
            }
            base.Dispose(disposing);
        }
    }
}
