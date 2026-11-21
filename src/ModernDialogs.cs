using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TresorManager
{
    public static class UiTheme
    {
        public static readonly Color HeaderBg = Color.FromArgb(15, 23, 42);
        public static readonly Color CyanAccent = Color.FromArgb(56, 189, 248);
        public static readonly Color Primary = Color.FromArgb(37, 99, 235);
        public static readonly Color PrimaryHover = Color.FromArgb(29, 78, 216);
        public static readonly Color Amber = Color.FromArgb(217, 119, 6);
        public static readonly Color AmberHover = Color.FromArgb(180, 83, 9);
        public static readonly Color Emerald = Color.FromArgb(21, 128, 61);
        public static readonly Color EmeraldBg = Color.FromArgb(220, 252, 231);
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);
        public static readonly Color DangerBg = Color.FromArgb(254, 242, 242);
        public static readonly Color DangerBorder = Color.FromArgb(252, 165, 165);
        public static readonly Color Surface = Color.FromArgb(248, 250, 252);
        public static readonly Color FooterBg = Color.FromArgb(241, 245, 249);
        public static readonly Color Border = Color.FromArgb(203, 213, 225);
        public static readonly Color Divider = Color.FromArgb(226, 232, 240);
        public static readonly Color TextMain = Color.FromArgb(15, 23, 42);
        public static readonly Color TextSecondary = Color.FromArgb(51, 65, 85);
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

        public static Panel CreateHeaderBanner(int width, int height, string title, string subtitle, Icon icon, out Bitmap iconBitmap)
        {
            iconBitmap = null;
            var headerPanel = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(width, height),
                BackColor = HeaderBg
            };

            int textLeft = 20;
            if (icon != null)
            {
                try
                {
                    using (var sized = new Icon(icon, new Size(48, 48)))
                    {
                        iconBitmap = sized.ToBitmap();
                    }
                    var pic = new PictureBox
                    {
                        Location = new Point(18, (height - 38) / 2),
                        Size = new Size(36, 36),
                        SizeMode = PictureBoxSizeMode.Zoom,
                        BackColor = Color.Transparent,
                        Image = iconBitmap
                    };
                    headerPanel.Controls.Add(pic);
                    textLeft = 64;
                }
                catch { }
            }

            var lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(textLeft, 13),
                Size = new Size(width - textLeft - 16, 24),
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };

            var lblSub = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = CyanAccent,
                Location = new Point(textLeft + 1, 38),
                Size = new Size(width - textLeft - 16, 18),
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };

            var accentLine = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 2,
                BackColor = CyanAccent
            };

            headerPanel.Controls.Add(lblTitle);
            headerPanel.Controls.Add(lblSub);
            headerPanel.Controls.Add(accentLine);
            return headerPanel;
        }

        public static void StylePrimaryButton(Button btn, Color? bg = null, Color? hover = null)
        {
            Color baseColor = bg ?? Primary;
            Color hoverColor = hover ?? PrimaryHover;
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = baseColor;
            btn.ForeColor = Color.White;
            btn.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btn.Cursor = Cursors.Hand;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = hoverColor;
            btn.FlatAppearance.MouseDownBackColor = hoverColor;
        }

        public static void StyleSecondaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = Color.White;
            btn.ForeColor = TextSecondary;
            btn.Font = new Font("Segoe UI", 9.2F, FontStyle.Regular);
            btn.Cursor = Cursors.Hand;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Border;
            btn.FlatAppearance.MouseOverBackColor = FooterBg;
            btn.FlatAppearance.MouseDownBackColor = Divider;
        }

        public static void StyleDangerButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = Color.White;
            btn.ForeColor = Danger;
            btn.Font = new Font("Segoe UI", 9.2F, FontStyle.Regular);
            btn.Cursor = Cursors.Hand;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = DangerBorder;
            btn.FlatAppearance.MouseOverBackColor = DangerBg;
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(254, 226, 226);
        }

        public static Panel CreateFramedInput(int x, int y, int width, out TextBox textBox, bool isPassword, out Button eyeButton)
        {
            var border = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(width, 36),
                BackColor = Border,
                Padding = new Padding(1)
            };
            var inner = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White
            };

            int tbWidth = isPassword ? width - 54 : width - 20;
            textBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Regular),
                ForeColor = TextMain,
                Location = new Point(10, 7),
                Size = new Size(tbWidth, 22),
                UseSystemPasswordChar = isPassword
            };

            textBox.GotFocus += (s, e) => border.BackColor = Primary;
            textBox.LostFocus += (s, e) => border.BackColor = Border;
            inner.Controls.Add(textBox);

            eyeButton = null;
            if (isPassword)
            {
                eyeButton = new Button
                {
                    Text = "👁",
                    Font = new Font("Segoe UI Symbol", 9.5F, FontStyle.Regular),
                    Location = new Point(width - 40, 2),
                    Size = new Size(34, 30),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.White,
                    ForeColor = TextMuted,
                    TabStop = false,
                    Cursor = Cursors.Hand
                };
                eyeButton.FlatAppearance.BorderSize = 0;
                eyeButton.FlatAppearance.MouseOverBackColor = FooterBg;
                inner.Controls.Add(eyeButton);
            }

            border.Controls.Add(inner);
            return border;
        }
    }

    public static class ModernDialogs
    {
        public static string PromptPassword(
            string title,
            string labelText,
            bool confirm,
            IWin32Window owner = null,
            Icon icon = null,
            Func<string, string> customValidator = null,
            string okButtonText = null)
        {
            Bitmap headerBmp = null;
            using (var f = new Form())
            using (var tooltip = new ToolTip())
            {
                int formWidth = 450;
                int formHeight = confirm ? 378 : 292;

                f.Text = title;
                f.ClientSize = new Size(formWidth, formHeight);
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                f.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
                f.BackColor = UiTheme.Surface;
                if (icon != null) f.Icon = icon;

                // 1. Header
                var header = UiTheme.CreateHeaderBanner(formWidth, 68, title, "AES-256-CBC + HMAC-SHA256 geschützter Tresor", icon, out headerBmp);
                f.Controls.Add(header);

                // 2. Main Password Input
                var lbl1 = new Label
                {
                    Text = labelText,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    ForeColor = UiTheme.TextMain,
                    Location = new Point(22, 84),
                    Size = new Size(formWidth - 44, 20),
                    AutoEllipsis = true
                };
                f.Controls.Add(lbl1);

                TextBox tb1;
                Button btnEye;
                var box1 = UiTheme.CreateFramedInput(22, 108, formWidth - 44, out tb1, true, out btnEye);
                tooltip.SetToolTip(btnEye, "Passwort ein-/ausblenden");
                f.Controls.Add(box1);

                // 3. Password strength bar (only in confirm mode)
                Panel strengthTrack = null;
                Panel strengthFill = null;
                Label lblStrength = null;
                TextBox tb2 = null;

                if (confirm)
                {
                    strengthTrack = new Panel
                    {
                        Location = new Point(22, 150),
                        Size = new Size(formWidth - 144, 5),
                        BackColor = UiTheme.Divider
                    };
                    strengthFill = new Panel
                    {
                        Location = new Point(0, 0),
                        Size = new Size(0, 5),
                        BackColor = UiTheme.Danger
                    };
                    strengthTrack.Controls.Add(strengthFill);

                    lblStrength = new Label
                    {
                        Text = "",
                        Font = new Font("Segoe UI", 8.2F, FontStyle.Bold),
                        ForeColor = UiTheme.TextMuted,
                        Location = new Point(formWidth - 116, 144),
                        Size = new Size(94, 16),
                        TextAlign = ContentAlignment.MiddleRight
                    };

                    f.Controls.Add(strengthTrack);
                    f.Controls.Add(lblStrength);

                    var lbl2 = new Label
                    {
                        Text = "Passwort zur Sicherheit wiederholen:",
                        Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                        ForeColor = UiTheme.TextMain,
                        Location = new Point(22, 170),
                        AutoSize = true
                    };
                    f.Controls.Add(lbl2);

                    Button dummyEye;
                    var box2 = UiTheme.CreateFramedInput(22, 194, formWidth - 44, out tb2, false, out dummyEye);
                    tb2.UseSystemPasswordChar = true;
                    f.Controls.Add(box2);
                }

                bool showPlain = false;
                btnEye.Click += (s, e) =>
                {
                    showPlain = !showPlain;
                    tb1.UseSystemPasswordChar = !showPlain;
                    if (tb2 != null) tb2.UseSystemPasswordChar = !showPlain;
                    btnEye.ForeColor = showPlain ? UiTheme.Primary : UiTheme.TextMuted;
                    tb1.Focus();
                };

                // 4. Caps Lock hint + Inline Error Label
                int feedbackY = confirm ? 238 : 152;
                var lblCaps = new Label
                {
                    Text = "⚠ Feststelltaste (Caps Lock) ist aktiviert",
                    Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                    ForeColor = UiTheme.Amber,
                    Location = new Point(22, feedbackY),
                    Size = new Size(formWidth - 44, 18),
                    Visible = Control.IsKeyLocked(Keys.CapsLock)
                };
                f.Controls.Add(lblCaps);

                var lblError = new Label
                {
                    Text = "",
                    Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                    ForeColor = UiTheme.Danger,
                    Location = new Point(22, feedbackY + 20),
                    Size = new Size(formWidth - 44, 42),
                    Visible = false
                };
                f.Controls.Add(lblError);

                Action updateCaps = () =>
                {
                    lblCaps.Visible = Control.IsKeyLocked(Keys.CapsLock);
                };

                Action updateStrength = () =>
                {
                    if (!confirm || strengthFill == null || lblStrength == null) return;
                    string p = tb1.Text ?? "";
                    if (p.Length == 0)
                    {
                        strengthFill.Width = 0;
                        lblStrength.Text = "";
                        return;
                    }
                    int score = EvaluatePasswordStrength(p);
                    int maxW = strengthTrack.Width;
                    if (score <= 1)
                    {
                        strengthFill.Width = maxW / 4;
                        strengthFill.BackColor = UiTheme.Danger;
                        lblStrength.Text = "Schwach";
                        lblStrength.ForeColor = UiTheme.Danger;
                    }
                    else if (score == 2)
                    {
                        strengthFill.Width = maxW / 2;
                        strengthFill.BackColor = UiTheme.Amber;
                        lblStrength.Text = "Mittel";
                        lblStrength.ForeColor = UiTheme.Amber;
                    }
                    else if (score == 3)
                    {
                        strengthFill.Width = (int)(maxW * 0.78);
                        strengthFill.BackColor = UiTheme.Primary;
                        lblStrength.Text = "Stark";
                        lblStrength.ForeColor = UiTheme.Primary;
                    }
                    else
                    {
                        strengthFill.Width = maxW;
                        strengthFill.BackColor = UiTheme.Emerald;
                        lblStrength.Text = "Sehr stark";
                        lblStrength.ForeColor = UiTheme.Emerald;
                    }
                };

                tb1.TextChanged += (s, e) =>
                {
                    if (lblError.Visible) lblError.Visible = false;
                    updateStrength();
                };
                tb1.KeyUp += (s, e) => updateCaps();
                tb1.GotFocus += (s, e) => updateCaps();

                if (tb2 != null)
                {
                    tb2.TextChanged += (s, e) => { if (lblError.Visible) lblError.Visible = false; };
                    tb2.KeyUp += (s, e) => updateCaps();
                    tb2.GotFocus += (s, e) => updateCaps();
                }

                // 5. Footer Bar & Action Buttons
                int footerH = 60;
                var footerPanel = new Panel
                {
                    Location = new Point(0, formHeight - footerH),
                    Size = new Size(formWidth, footerH),
                    BackColor = UiTheme.FooterBg
                };
                footerPanel.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiTheme.Divider });

                var cancel = new Button
                {
                    Text = "Abbrechen",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(formWidth - 234, 13),
                    Size = new Size(100, 34)
                };
                UiTheme.StyleSecondaryButton(cancel);

                string defaultOkText = okButtonText ?? (confirm ? "Speichern" : "Entsperren");
                var ok = new Button
                {
                    Text = defaultOkText,
                    Location = new Point(formWidth - 126, 13),
                    Size = new Size(106, 34)
                };
                UiTheme.StylePrimaryButton(ok);

                bool isBusy = false;
                f.FormClosing += (s, e) =>
                {
                    if (isBusy) e.Cancel = true;
                };

                ok.Click += async (s, e) =>
                {
                    if (isBusy) return;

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
                        isBusy = true;
                        ok.Enabled = false;
                        cancel.Enabled = false;
                        tb1.Enabled = false;
                        if (tb2 != null) tb2.Enabled = false;
                        btnEye.Enabled = false;
                        ok.Text = "Prüfe...";
                        f.Cursor = Cursors.WaitCursor;

                        string candidate = tb1.Text;
                        string err = null;
                        try
                        {
                            err = await Task.Run(() => customValidator(candidate));
                        }
                        catch (Exception ex)
                        {
                            err = ex.Message;
                        }
                        finally
                        {
                            isBusy = false;
                            if (!f.IsDisposed)
                            {
                                f.Cursor = Cursors.Default;
                                ok.Text = defaultOkText;
                                ok.Enabled = true;
                                cancel.Enabled = true;
                                tb1.Enabled = true;
                                if (tb2 != null) tb2.Enabled = true;
                                btnEye.Enabled = true;
                            }
                        }

                        if (f.IsDisposed) return;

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
                f.Activated += (s, e) => updateCaps();
                f.Shown += (s, e) => { f.Activate(); tb1.Focus(); updateCaps(); };

                DialogResult res = owner != null ? f.ShowDialog(owner) : f.ShowDialog();
                if (headerBmp != null) headerBmp.Dispose();
                return res == DialogResult.OK ? tb1.Text : null;
            }
        }

        public static string PromptText(
            string title,
            string subtitle,
            string labelText,
            string initialValue,
            IWin32Window owner = null,
            Icon icon = null,
            Func<string, string> validator = null)
        {
            Bitmap headerBmp = null;
            using (var f = new Form())
            {
                int formWidth = 440;
                int formHeight = 252;

                f.Text = title;
                f.ClientSize = new Size(formWidth, formHeight);
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                f.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
                f.BackColor = UiTheme.Surface;
                if (icon != null) f.Icon = icon;

                var header = UiTheme.CreateHeaderBanner(formWidth, 68, title, subtitle, icon, out headerBmp);
                f.Controls.Add(header);

                var lbl = new Label
                {
                    Text = labelText,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    ForeColor = UiTheme.TextMain,
                    Location = new Point(22, 84),
                    AutoSize = true
                };
                f.Controls.Add(lbl);

                TextBox tb;
                Button dummy;
                var box = UiTheme.CreateFramedInput(22, 108, formWidth - 44, out tb, false, out dummy);
                tb.Text = initialValue ?? "";
                f.Controls.Add(box);

                var lblError = new Label
                {
                    Text = "",
                    Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                    ForeColor = UiTheme.Danger,
                    Location = new Point(22, 150),
                    Size = new Size(formWidth - 44, 34),
                    Visible = false
                };
                f.Controls.Add(lblError);

                tb.TextChanged += (s, e) => { if (lblError.Visible) lblError.Visible = false; };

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
                    Location = new Point(formWidth - 228, 13),
                    Size = new Size(100, 34)
                };
                UiTheme.StyleSecondaryButton(cancel);

                var ok = new Button
                {
                    Text = "Speichern",
                    Location = new Point(formWidth - 120, 13),
                    Size = new Size(100, 34)
                };
                UiTheme.StylePrimaryButton(ok);

                ok.Click += (s, e) =>
                {
                    string val = (tb.Text ?? "").Trim();
                    string err = validator != null ? validator(val) : (string.IsNullOrWhiteSpace(val) ? "Bitte gib einen Namen ein." : null);
                    if (!string.IsNullOrEmpty(err))
                    {
                        lblError.Text = err;
                        lblError.Visible = true;
                        tb.Focus();
                        tb.SelectAll();
                        return;
                    }
                    f.DialogResult = DialogResult.OK;
                    f.Close();
                };

                footer.Controls.Add(cancel);
                footer.Controls.Add(ok);
                f.Controls.Add(footer);

                f.AcceptButton = ok;
                f.CancelButton = cancel;
                f.Shown += (s, e) => { f.Activate(); tb.Focus(); tb.SelectAll(); };

                DialogResult res = owner != null ? f.ShowDialog(owner) : f.ShowDialog();
                if (headerBmp != null) headerBmp.Dispose();
                return res == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }

        private static int EvaluatePasswordStrength(string password)
        {
            int score = 0;
            if (password.Length >= 8) score++;
            if (password.Length >= 12) score++;

            bool hasLower = false, hasUpper = false, hasDigit = false, hasSymbol = false;
            foreach (char c in password)
            {
                if (char.IsLower(c)) hasLower = true;
                else if (char.IsUpper(c)) hasUpper = true;
                else if (char.IsDigit(c)) hasDigit = true;
                else hasSymbol = true;
            }

            int classes = (hasLower ? 1 : 0) + (hasUpper ? 1 : 0) + (hasDigit ? 1 : 0) + (hasSymbol ? 1 : 0);
            if (classes >= 2) score++;
            if (classes >= 3 && password.Length >= 10) score++;
            if (password.Length < 6) score = Math.Min(score, 1);
            return score;
        }
    }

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
            IShellItem dirItem = null;
            IShellItem resItem = null;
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
                    Guid shellItemGuid = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                    if (SHCreateItemFromParsingName(initialDir, IntPtr.Zero, shellItemGuid, out dirItem) >= 0 && dirItem != null)
                    {
                        dlg.SetFolder(dirItem);
                    }
                }

                int hr = dlg.Show(owner != null ? owner.Handle : IntPtr.Zero);
                if (hr < 0) return null;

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
                if (resItem != null && Marshal.IsComObject(resItem)) Marshal.ReleaseComObject(resItem);
                if (dirItem != null && Marshal.IsComObject(dirItem)) Marshal.ReleaseComObject(dirItem);
                if (dlg != null && Marshal.IsComObject(dlg)) Marshal.ReleaseComObject(dlg);
            }
        }
    }
}
