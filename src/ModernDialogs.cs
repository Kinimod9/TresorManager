using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TresorManager
{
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
}
