using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TresorManager
{
    public class SettingsDialog : Form
    {
        private readonly AppSettings _settings;
        private CheckBox _chkLockOnWinL;
        private ComboBox _cmbIdle;
        private CheckBox _chkCleanTraces;
        private CheckBox _chkShred;
        private CheckBox _chkTrayNotify;
        private Label _lblStartMenuStatus;
        private Bitmap _headerBmp;

        private static readonly int[] IdleOptions = new[] { 0, 5, 15, 30, 60 };

        public SettingsDialog(AppSettings settings, Icon icon = null)
        {
            _settings = settings ?? new AppSettings();
            int formWidth = 480;
            int formHeight = 408;

            Text = "Einstellungen";
            ClientSize = new Size(formWidth, formHeight);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            BackColor = UiTheme.Surface;
            if (icon != null) Icon = icon;

            var header = UiTheme.CreateHeaderBanner(formWidth, 68, "Einstellungen", "Sicherheit, Auto-Sperre & Windows-Integration", icon, out _headerBmp);
            Controls.Add(header);

            _chkLockOnWinL = new CheckBox
            {
                Text = "Bei Windows-Sperre (Win+L) & Standby automatisch sperren",
                Font = new Font("Segoe UI", 9.3F, FontStyle.Bold),
                ForeColor = UiTheme.TextMain,
                Location = new Point(22, 86),
                AutoSize = true,
                Checked = _settings.LockOnSessionLockOrSuspend
            };
            Controls.Add(_chkLockOnWinL);

            var lblIdle = new Label
            {
                Text = "Inaktivitäts-Sperre (wenn keine Maus-/Tastatureingabe):",
                Font = new Font("Segoe UI", 9.2F, FontStyle.Regular),
                ForeColor = UiTheme.TextSecondary,
                Location = new Point(22, 122),
                AutoSize = true
            };
            Controls.Add(lblIdle);

            _cmbIdle = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(22, 146),
                Size = new Size(210, 26),
                Font = new Font("Segoe UI", 9.2F, FontStyle.Regular)
            };
            _cmbIdle.Items.AddRange(new object[]
            {
                "Aus (nur bei Explorer-Schließen)",
                "Nach 5 Minuten Inaktivität",
                "Nach 15 Minuten Inaktivität",
                "Nach 30 Minuten Inaktivität",
                "Nach 60 Minuten Inaktivität"
            });
            int idx = Array.IndexOf(IdleOptions, _settings.IdleLockMinutes);
            _cmbIdle.SelectedIndex = idx >= 0 ? idx : 0;
            Controls.Add(_cmbIdle);

            _chkCleanTraces = new CheckBox
            {
                Text = "Windows-Spuren (Recent & Office-MRU) beim Sperren bereinigen",
                Font = new Font("Segoe UI", 9.2F, FontStyle.Regular),
                ForeColor = UiTheme.TextMain,
                Location = new Point(22, 188),
                AutoSize = true,
                Checked = _settings.CleanTracesOnLock
            };
            Controls.Add(_chkCleanTraces);

            _chkShred = new CheckBox
            {
                Text = "Klartextdateien vor dem Löschen sicher überschreiben (Shredding)",
                Font = new Font("Segoe UI", 9.2F, FontStyle.Regular),
                ForeColor = UiTheme.TextMain,
                Location = new Point(22, 218),
                AutoSize = true,
                Checked = _settings.SecureShredOnLock
            };
            Controls.Add(_chkShred);

            _chkTrayNotify = new CheckBox
            {
                Text = "Abschluss-Hinweis im Infobereich beim Sperren anzeigen",
                Font = new Font("Segoe UI", 9.2F, FontStyle.Regular),
                ForeColor = UiTheme.TextMain,
                Location = new Point(22, 248),
                AutoSize = true,
                Checked = _settings.ShowTrayNotifications
            };
            Controls.Add(_chkTrayNotify);

            var divider = new Panel
            {
                Location = new Point(22, 286),
                Size = new Size(formWidth - 44, 1),
                BackColor = UiTheme.Divider
            };
            Controls.Add(divider);

            var btnStartMenu = new Button
            {
                Text = "Startmenü-Verknüpfung erstellen / reparieren",
                Location = new Point(22, 300),
                Size = new Size(276, 32)
            };
            UiTheme.StyleSecondaryButton(btnStartMenu);
            btnStartMenu.Click += (s, e) =>
            {
                try
                {
                    VaultConfig.CreateStartMenuShortcut();
                    _lblStartMenuStatus.Text = "✓ Im Startmenü angelegt";
                    _lblStartMenuStatus.ForeColor = UiTheme.Emerald;
                }
                catch (Exception ex)
                {
                    _lblStartMenuStatus.Text = "Fehler: " + ex.Message;
                    _lblStartMenuStatus.ForeColor = UiTheme.Danger;
                }
            };
            Controls.Add(btnStartMenu);

            _lblStartMenuStatus = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.6F, FontStyle.Bold),
                Location = new Point(308, 307),
                Size = new Size(154, 20),
                AutoEllipsis = true
            };
            Controls.Add(_lblStartMenuStatus);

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
                Text = "Speichern",
                Location = new Point(formWidth - 126, 13),
                Size = new Size(106, 34)
            };
            UiTheme.StylePrimaryButton(ok);
            ok.Click += (s, e) =>
            {
                _settings.LockOnSessionLockOrSuspend = _chkLockOnWinL.Checked;
                _settings.IdleLockMinutes = IdleOptions[Math.Max(0, _cmbIdle.SelectedIndex)];
                _settings.CleanTracesOnLock = _chkCleanTraces.Checked;
                _settings.SecureShredOnLock = _chkShred.Checked;
                _settings.ShowTrayNotifications = _chkTrayNotify.Checked;
                DialogResult = DialogResult.OK;
                Close();
            };

            footer.Controls.Add(cancel);
            footer.Controls.Add(ok);
            Controls.Add(footer);

            AcceptButton = ok;
            CancelButton = cancel;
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
