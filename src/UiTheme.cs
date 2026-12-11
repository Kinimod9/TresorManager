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
}
