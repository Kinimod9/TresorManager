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
    public class OpenVaultSession : IDisposable
    {
        public VaultEntry Entry { get; set; }
        public ProtectedSessionSecret Secret { get; set; }
        public DateTime OpenedAt { get; set; }
        public bool ExplorerSeen { get; set; }
        public bool IsLocking { get; set; }
        public Mutex VaultMutex { get; set; }

        public void Dispose()
        {
            if (Secret != null)
            {
                Secret.Dispose();
                Secret = null;
            }
            if (VaultMutex != null)
            {
                try { VaultMutex.ReleaseMutex(); } catch { }
                try { VaultMutex.Dispose(); } catch { }
                VaultMutex = null;
            }
        }
    }

    internal sealed class ModernListView : ListView
    {
        public ModernListView()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            UpdateStyles();
        }
    }

    public class MainForm : Form
    {
        private readonly VaultConfig _config;
        private readonly Icon _appIcon;
        private readonly Dictionary<string, OpenVaultSession> _openSessions = new Dictionary<string, OpenVaultSession>(StringComparer.OrdinalIgnoreCase);

        private Bitmap _headerIconBmp;
        private Label _lblBadge;
        private Button _btnSettings;
        private ModernListView _listView;
        private Label _lblEmptyHint;
        private Button _btnOpenLock;
        private Button _btnNew;
        private Button _btnRename;
        private Button _btnSetShortcut;
        private Button _btnChangePw;
        private Button _btnBackup;
        private Button _btnRemove;
        private Button _btnLockAll;
        private Label _statusLabel;
        private ContextMenuStrip _rowMenu;
        private ContextMenuStrip _backupMenu;
        private System.Windows.Forms.Timer _watchTimer;
        private bool _isBusy;
        private int _sortColumn = 0;
        private bool _sortAscending = true;

        public MainForm(Icon appIcon)
        {
            _config = VaultConfig.Load();
            _appIcon = appIcon;
            if (appIcon != null) Icon = appIcon;

            InitializeUi();
            RefreshList();

            _watchTimer = new System.Windows.Forms.Timer { Interval = 650 };
            _watchTimer.Tick += WatchTimer_Tick;
            _watchTimer.Start();

            FormClosing += MainForm_FormClosing;
            SystemEvents.SessionEnding += SystemEvents_SessionEnding;
            SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
        }

        private void InitializeUi()
        {
            Text = "Tresor Manager – Passwortgeschützte Ordner (AES-256)";
            ClientSize = new Size(880, 520);
            MinimumSize = new Size(840, 440);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            BackColor = UiTheme.Surface;
            KeyPreview = true;
            AllowDrop = true;
            KeyDown += MainForm_KeyDown;
            DragEnter += MainForm_DragEnter;
            DragDrop += MainForm_DragDrop;

            // 1. Dark-Slate Header Banner
            var headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = UiTheme.HeaderBg
            };

            int textLeft = 22;
            if (_appIcon != null)
            {
                try
                {
                    using (var sized = new Icon(_appIcon, new Size(48, 48)))
                    {
                        _headerIconBmp = sized.ToBitmap();
                    }
                    var pic = new PictureBox
                    {
                        Location = new Point(20, 18),
                        Size = new Size(40, 40),
                        SizeMode = PictureBoxSizeMode.Zoom,
                        BackColor = Color.Transparent,
                        Image = _headerIconBmp
                    };
                    headerPanel.Controls.Add(pic);
                    textLeft = 72;
                }
                catch { }
            }

            var lblHeader = new Label
            {
                Text = "Tresor Manager",
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(textLeft, 13),
                AutoSize = true,
                BackColor = Color.Transparent
            };

            var lblSub = new Label
            {
                Text = "AES-256-CBC + HMAC-SHA256 • DPAPI-RAM-Schutz • Automatisches Sperren",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Regular),
                ForeColor = UiTheme.CyanAccent,
                Location = new Point(textLeft + 1, 43),
                AutoSize = true,
                BackColor = Color.Transparent
            };

            _lblBadge = new Label
            {
                Text = "Alle gesperrt",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(134, 239, 172),
                BackColor = Color.FromArgb(30, 41, 59),
                AutoSize = false,
                Size = new Size(168, 28),
                TextAlign = ContentAlignment.MiddleCenter,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(ClientSize.Width - 234, 23)
            };

            _btnSettings = new Button
            {
                Text = "⚙",
                Font = new Font("Segoe UI Symbol", 12F, FontStyle.Regular),
                ForeColor = Color.FromArgb(203, 213, 225),
                BackColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(34, 28),
                Location = new Point(ClientSize.Width - 54, 23),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Cursor = Cursors.Hand,
                TabStop = false
            };
            _btnSettings.FlatAppearance.BorderSize = 0;
            _btnSettings.FlatAppearance.MouseOverBackColor = Color.FromArgb(51, 65, 85);
            _btnSettings.Click += BtnSettings_Click;
            var tt = new ToolTip();
            tt.SetToolTip(_btnSettings, "Einstellungen (Auto-Sperre, Shredding, Startmenü)");

            var accentLine = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 2,
                BackColor = UiTheme.CyanAccent
            };

            headerPanel.Controls.Add(lblHeader);
            headerPanel.Controls.Add(lblSub);
            headerPanel.Controls.Add(_lblBadge);
            headerPanel.Controls.Add(_btnSettings);
            headerPanel.Controls.Add(accentLine);

            // 2. Footer Status Bar
            var statusBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 36,
                BackColor = UiTheme.FooterBg
            };
            statusBar.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiTheme.Divider });

            _statusLabel = new Label
            {
                Text = "Bereit. Doppelklick öffnet einen Tresor • Ordner oder .vault-Datei hierher ziehen zum Erstellen/Importieren.",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Regular),
                ForeColor = UiTheme.TextSecondary,
                Location = new Point(20, 9),
                Size = new Size(620, 20),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                AutoEllipsis = true
            };

            _btnLockAll = new Button
            {
                Text = "Alle sperren",
                Size = new Size(96, 24),
                Location = new Point(ClientSize.Width - 216, 6),
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                Visible = false
            };
            UiTheme.StylePrimaryButton(_btnLockAll, UiTheme.Amber, UiTheme.AmberHover);
            _btnLockAll.Font = new Font("Segoe UI", 8.2F, FontStyle.Bold);
            _btnLockAll.Click += async (s, e) => await LockAllOpenVaultsAsync();

            var lblCryptoTag = new Label
            {
                Text = "AES-256 aktiv",
                Font = new Font("Segoe UI", 8.2F, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(ClientSize.Width - 112, 9),
                Size = new Size(94, 18),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };

            statusBar.Controls.Add(_statusLabel);
            statusBar.Controls.Add(_btnLockAll);
            statusBar.Controls.Add(lblCryptoTag);

            // 3. Action Toolbar Panel
            var actionBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = UiTheme.Surface,
                Padding = new Padding(20, 12, 20, 12)
            };

            _btnOpenLock = new Button { Text = "Öffnen", Location = new Point(20, 12), Size = new Size(122, 36) };
            UiTheme.StylePrimaryButton(_btnOpenLock);
            _btnOpenLock.Click += async (s, e) => await OpenOrLockSelectedAsync();

            _btnNew = new Button { Text = "+ Neuer Tresor", Location = new Point(150, 12), Size = new Size(122, 36) };
            UiTheme.StyleSecondaryButton(_btnNew);
            _btnNew.Click += async (s, e) => await CreateNewVaultAsync(null);

            _btnRename = new Button { Text = "Umbenennen", Location = new Point(280, 12), Size = new Size(106, 36) };
            UiTheme.StyleSecondaryButton(_btnRename);
            _btnRename.Click += BtnRename_Click;

            _btnSetShortcut = new Button { Text = "Verknüpfung...", Location = new Point(394, 12), Size = new Size(120, 36) };
            UiTheme.StyleSecondaryButton(_btnSetShortcut);
            _btnSetShortcut.Click += BtnSetShortcut_Click;

            _btnChangePw = new Button { Text = "Passwort", Location = new Point(522, 12), Size = new Size(92, 36) };
            UiTheme.StyleSecondaryButton(_btnChangePw);
            _btnChangePw.Click += async (s, e) => await ChangePasswordAsync();

            _btnBackup = new Button { Text = "Backup ▾", Location = new Point(622, 12), Size = new Size(92, 36) };
            UiTheme.StyleSecondaryButton(_btnBackup);
            _btnBackup.Click += (s, e) => _backupMenu.Show(_btnBackup, new Point(0, _btnBackup.Height));

            _btnRemove = new Button
            {
                Text = "Löschen",
                Location = new Point(ClientSize.Width - 110, 12),
                Size = new Size(90, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            UiTheme.StyleDangerButton(_btnRemove);
            _btnRemove.Click += BtnRemove_Click;

            actionBar.Controls.Add(_btnOpenLock);
            actionBar.Controls.Add(_btnNew);
            actionBar.Controls.Add(_btnRename);
            actionBar.Controls.Add(_btnSetShortcut);
            actionBar.Controls.Add(_btnChangePw);
            actionBar.Controls.Add(_btnBackup);
            actionBar.Controls.Add(_btnRemove);

            // 4. Main Content Area (Card with Owner-Drawn ListView)
            var contentWrapper = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 16, 20, 4),
                BackColor = UiTheme.Surface
            };

            var cardBorder = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Divider,
                Padding = new Padding(1)
            };

            var cardInner = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White
            };

            var rowHeightSpacer = new ImageList { ImageSize = new Size(1, 44) };

            _listView = new ModernListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                HeaderStyle = ColumnHeaderStyle.Clickable,
                OwnerDraw = true,
                SmallImageList = rowHeightSpacer
            };
            _listView.Columns.Add("Tresor", 185);
            _listView.Columns.Add("Status", 132);
            _listView.Columns.Add("Größe", 88);
            _listView.Columns.Add("Geändert", 128);
            _listView.Columns.Add("Verknüpfung (.lnk)", 300);

            _listView.DrawColumnHeader += ListView_DrawColumnHeader;
            _listView.DrawItem += ListView_DrawItem;
            _listView.DrawSubItem += ListView_DrawSubItem;
            _listView.ColumnClick += ListView_ColumnClick;
            _listView.SelectedIndexChanged += (s, e) => UpdateButtons();
            _listView.DoubleClick += async (s, e) => await OpenOrLockSelectedAsync();
            _listView.MouseClick += ListView_MouseClick;
            _listView.Resize += (s, e) => AdjustLastColumnWidth();

            _lblEmptyHint = new Label
            {
                Text = "Noch keine Tresore vorhanden.\nKlicke unten auf '+ Neuer Tresor' oder ziehe einen bestehenden Ordner direkt hier hinein.",
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill,
                Visible = false
            };

            cardInner.Controls.Add(_listView);
            cardInner.Controls.Add(_lblEmptyHint);
            cardBorder.Controls.Add(cardInner);
            contentWrapper.Controls.Add(cardBorder);

            InitializeMenus();

            Controls.Add(contentWrapper);
            Controls.Add(actionBar);
            Controls.Add(statusBar);
            Controls.Add(headerPanel);

            AdjustLastColumnWidth();
            UpdateButtons();
        }

        private void InitializeMenus()
        {
            _rowMenu = new ContextMenuStrip();
            _backupMenu = new ContextMenuStrip();

            var miExport = new ToolStripMenuItem("Backup exportieren (.vault)...");
            miExport.Click += (s, e) => ExportSelectedVault();

            var miImport = new ToolStripMenuItem("Tresor importieren (.vault)...");
            miImport.Click += (s, e) => ImportVaultFromFile(null);

            _backupMenu.Items.Add(miExport);
            _backupMenu.Items.Add(miImport);
            _backupMenu.Opening += (s, e) =>
            {
                var sel = GetSelectedVault();
                miExport.Enabled = !_isBusy && sel != null && File.Exists(sel.VaultPath) && !IsVaultOpen(sel);
                miImport.Enabled = !_isBusy;
            };
        }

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

        private void ListView_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (_sortColumn == e.Column)
            {
                _sortAscending = !_sortAscending;
            }
            else
            {
                _sortColumn = e.Column;
                _sortAscending = true;
            }
            RefreshList();
        }

        private void ListView_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            var hit = _listView.HitTest(e.Location);
            if (hit.Item == null) return;
            hit.Item.Selected = true;

            var v = hit.Item.Tag as VaultEntry;
            if (v == null) return;

            bool open = IsVaultOpen(v);
            bool exists = File.Exists(v.VaultPath);
            bool hasShortcut = !string.IsNullOrEmpty(v.ShortcutPath) && File.Exists(v.ShortcutPath);

            _rowMenu.Items.Clear();

            var miToggle = new ToolStripMenuItem(open ? "Jetzt sperren" : "Öffnen");
            miToggle.Font = new Font(miToggle.Font, FontStyle.Bold);
            miToggle.Enabled = !_isBusy && (open || exists);
            miToggle.Click += async (s, ev) => await OpenOrLockSelectedAsync();
            _rowMenu.Items.Add(miToggle);

            if (open && Directory.Exists(v.WorkFolderPath))
            {
                var miShowFolder = new ToolStripMenuItem("Im Explorer anzeigen");
                miShowFolder.Click += (s, ev) => VaultLockHelper.FocusOrOpenExplorerFolder(v.WorkFolderPath);
                _rowMenu.Items.Add(miShowFolder);
            }

            _rowMenu.Items.Add(new ToolStripSeparator());

            var miShortcut = new ToolStripMenuItem("Verknüpfung setzen...");
            miShortcut.Enabled = !_isBusy && exists;
            miShortcut.Click += BtnSetShortcut_Click;
            _rowMenu.Items.Add(miShortcut);

            if (hasShortcut)
            {
                var miRevealLnk = new ToolStripMenuItem("Verknüpfung im Explorer zeigen");
                miRevealLnk.Click += (s, ev) =>
                {
                    try { Process.Start("explorer.exe", "/select,\"" + v.ShortcutPath + "\""); } catch { }
                };
                _rowMenu.Items.Add(miRevealLnk);
            }

            var miRename = new ToolStripMenuItem("Umbenennen...");
            miRename.Enabled = !_isBusy && exists && !open;
            miRename.Click += BtnRename_Click;
            _rowMenu.Items.Add(miRename);

            var miChangePw = new ToolStripMenuItem("Passwort ändern...");
            miChangePw.Enabled = !_isBusy && exists && !open;
            miChangePw.Click += async (s, ev) => await ChangePasswordAsync();
            _rowMenu.Items.Add(miChangePw);

            var miExport = new ToolStripMenuItem("Backup exportieren (.vault)...");
            miExport.Enabled = !_isBusy && exists && !open;
            miExport.Click += (s, ev) => ExportSelectedVault();
            _rowMenu.Items.Add(miExport);

            _rowMenu.Items.Add(new ToolStripSeparator());

            var miDelete = new ToolStripMenuItem("Löschen...");
            miDelete.ForeColor = UiTheme.Danger;
            miDelete.Enabled = !_isBusy && !open;
            miDelete.Click += BtnRemove_Click;
            _rowMenu.Items.Add(miDelete);

            _rowMenu.Show(_listView, e.Location);
        }

        private void AdjustLastColumnWidth()
        {
            if (_listView == null || _listView.Columns.Count < 5) return;
            int fixedWidth = 0;
            for (int i = 0; i < 4; i++) fixedWidth += _listView.Columns[i].Width;
            int rem = _listView.ClientSize.Width - fixedWidth - 4;
            _listView.Columns[4].Width = Math.Max(180, rem);
        }

        private void ListView_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var bg = new SolidBrush(UiTheme.FooterBg))
            using (var pen = new Pen(UiTheme.Divider))
            using (var font = new Font("Segoe UI", 8.8F, FontStyle.Bold))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

                string headerText = e.Header.Text;
                if (e.ColumnIndex == _sortColumn)
                {
                    headerText += _sortAscending ? "  ▲" : "  ▼";
                }
                var textRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 14, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, headerText, font, textRect,
                    e.ColumnIndex == _sortColumn ? UiTheme.TextMain : UiTheme.TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        private void ListView_DrawItem(object sender, DrawListViewItemEventArgs e)
        {
            // Handled per sub-item for crisp full-row rendering
        }

        private void ListView_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var v = e.Item.Tag as VaultEntry;
            bool selected = e.Item.Selected;
            bool open = v != null && IsVaultOpen(v);

            Color rowBg = selected
                ? Color.FromArgb(239, 246, 255)
                : (e.ItemIndex % 2 == 1 ? Color.FromArgb(250, 252, 255) : Color.White);

            using (var bgBrush = new SolidBrush(rowBg))
            using (var sepPen = new Pen(Color.FromArgb(241, 245, 249)))
            {
                g.FillRectangle(bgBrush, e.Bounds);
                g.DrawLine(sepPen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }

            if (selected && e.ColumnIndex == 0)
            {
                using (var accent = new SolidBrush(UiTheme.Primary))
                {
                    g.FillRectangle(accent, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
                }
            }

            if (e.ColumnIndex == 0)
            {
                string glyph = open ? "🔓" : "🔒";
                var glyphRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, 24, e.Bounds.Height);
                TextRenderer.DrawText(g, glyph, new Font("Segoe UI Emoji", 9.5F), glyphRect,
                    open ? UiTheme.Emerald : UiTheme.TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

                var nameRect = new Rectangle(e.Bounds.X + 34, e.Bounds.Y, e.Bounds.Width - 40, e.Bounds.Height);
                using (var boldFont = new Font("Segoe UI", 9.8F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, e.SubItem.Text, boldFont, nameRect, UiTheme.TextMain,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
            }
            else if (e.ColumnIndex == 1)
            {
                string status = e.SubItem.Text;
                Color pillBg, pillFg;
                if (open)
                {
                    pillBg = UiTheme.EmeraldBg;
                    pillFg = UiTheme.Emerald;
                }
                else if (status == "Fehlt")
                {
                    pillBg = Color.FromArgb(254, 226, 226);
                    pillFg = UiTheme.Danger;
                }
                else
                {
                    pillBg = Color.FromArgb(241, 245, 249);
                    pillFg = Color.FromArgb(51, 65, 85);
                }

                var pillRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 10, Math.Min(110, e.Bounds.Width - 16), e.Bounds.Height - 20);
                using (var path = CreateRoundedRect(pillRect, 10))
                using (var pillBrush = new SolidBrush(pillBg))
                {
                    g.FillPath(pillBrush, path);
                }

                using (var pillFont = new Font("Segoe UI", 8.4F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, status, pillFont, pillRect, pillFg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
            }
            else
            {
                bool isMissingShortcut = (e.ColumnIndex == 4 && e.SubItem.Text.StartsWith("Keine", StringComparison.Ordinal));
                var textRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height);
                TextRenderer.DrawText(g, e.SubItem.Text, Font, textRect,
                    isMissingShortcut ? UiTheme.TextMuted : UiTheme.TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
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

        private List<VaultEntry> GetSortedVaults()
        {
            var list = new List<VaultEntry>(_config.Vaults);
            list.Sort((a, b) =>
            {
                int cmp = 0;
                switch (_sortColumn)
                {
                    case 0:
                        cmp = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
                        break;
                    case 1:
                        int sa = IsVaultOpen(a) ? 0 : (File.Exists(a.VaultPath) ? 1 : 2);
                        int sb = IsVaultOpen(b) ? 0 : (File.Exists(b.VaultPath) ? 1 : 2);
                        cmp = sa.CompareTo(sb);
                        break;
                    case 2:
                        long la = File.Exists(a.VaultPath) ? new FileInfo(a.VaultPath).Length : -1;
                        long lb = File.Exists(b.VaultPath) ? new FileInfo(b.VaultPath).Length : -1;
                        cmp = la.CompareTo(lb);
                        break;
                    case 3:
                        DateTime da = File.Exists(a.VaultPath) ? File.GetLastWriteTimeUtc(a.VaultPath) : DateTime.MinValue;
                        DateTime db = File.Exists(b.VaultPath) ? File.GetLastWriteTimeUtc(b.VaultPath) : DateTime.MinValue;
                        cmp = da.CompareTo(db);
                        break;
                    case 4:
                        string pa = (!string.IsNullOrEmpty(a.ShortcutPath) && File.Exists(a.ShortcutPath)) ? a.ShortcutPath : "";
                        string pb = (!string.IsNullOrEmpty(b.ShortcutPath) && File.Exists(b.ShortcutPath)) ? b.ShortcutPath : "";
                        cmp = string.Compare(pa, pb, StringComparison.CurrentCultureIgnoreCase);
                        break;
                }
                if (cmp == 0) cmp = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
                return _sortAscending ? cmp : -cmp;
            });
            return list;
        }

        private void RefreshList()
        {
            string prevSelected = GetSelectedVault() != null ? GetSelectedVault().VaultPath : null;
            _listView.BeginUpdate();
            _listView.Items.Clear();

            int openCount = 0;
            foreach (var v in GetSortedVaults())
            {
                bool open = IsVaultOpen(v);
                if (open) openCount++;

                bool exists = File.Exists(v.VaultPath);
                string statusText = open ? "Geöffnet" : (exists ? "Gesperrt" : "Fehlt");
                string sizeText = exists ? FormatSize(new FileInfo(v.VaultPath).Length) : "-";
                string modText = exists ? File.GetLastWriteTime(v.VaultPath).ToString("dd.MM.yyyy HH:mm") : "-";
                string shortcutText = (!string.IsNullOrEmpty(v.ShortcutPath) && File.Exists(v.ShortcutPath))
                    ? v.ShortcutPath
                    : "Keine Verknüpfung";

                var item = new ListViewItem(v.Name);
                item.SubItems.Add(statusText);
                item.SubItems.Add(sizeText);
                item.SubItems.Add(modText);
                item.SubItems.Add(shortcutText);
                item.Tag = v;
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
            _listView.Invalidate();

            _lblEmptyHint.Visible = (_config.Vaults.Count == 0);

            int total = _config.Vaults.Count;
            if (openCount > 0)
            {
                _lblBadge.Text = openCount == 1 ? "1 Tresor geöffnet" : (openCount + " Tresore geöffnet");
                _lblBadge.ForeColor = Color.FromArgb(253, 224, 71);
                _lblBadge.BackColor = Color.FromArgb(69, 26, 3);
            }
            else
            {
                _lblBadge.Text = total == 0 ? "Kein Tresor" : (total + (total == 1 ? " Tresor • Gesperrt" : " Tresore • Gesperrt"));
                _lblBadge.ForeColor = Color.FromArgb(134, 239, 172);
                _lblBadge.BackColor = Color.FromArgb(20, 83, 45);
            }

            _btnLockAll.Visible = (openCount > 0);
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            var sel = GetSelectedVault();
            bool hasSel = sel != null;
            bool isOpen = hasSel && IsVaultOpen(sel);
            bool exists = hasSel && File.Exists(sel.VaultPath);

            _btnOpenLock.Enabled = !_isBusy && hasSel && (isOpen || exists);
            _btnOpenLock.Text = isOpen ? "Jetzt sperren" : "Öffnen";
            UiTheme.StylePrimaryButton(_btnOpenLock,
                isOpen ? UiTheme.Amber : UiTheme.Primary,
                isOpen ? UiTheme.AmberHover : UiTheme.PrimaryHover);

            _btnNew.Enabled = !_isBusy;
            _btnRename.Enabled = !_isBusy && hasSel && exists && !isOpen;
            _btnSetShortcut.Enabled = !_isBusy && hasSel && exists;
            _btnChangePw.Enabled = !_isBusy && hasSel && exists && !isOpen;
            _btnBackup.Enabled = !_isBusy;
            _btnRemove.Enabled = !_isBusy && hasSel && !isOpen;
            _btnLockAll.Enabled = !_isBusy;
            _btnSettings.Enabled = !_isBusy;
        }

        private void SetBusy(bool busy, string statusText = null)
        {
            _isBusy = busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
            if (statusText != null) _statusLabel.Text = statusText;
            UpdateButtons();
        }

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

        private void SystemEvents_SessionEnding(object sender, SessionEndingEventArgs e)
        {
            LockAllOpenVaultsSynchronously(true);
        }

        private void SystemEvents_SessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock && _config.Settings.LockOnSessionLockOrSuspend && _openSessions.Count > 0)
            {
                LockAllOpenVaultsSynchronously(true);
            }
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend && _config.Settings.LockOnSessionLockOrSuspend && _openSessions.Count > 0)
            {
                LockAllOpenVaultsSynchronously(true);
            }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_openSessions.Count == 0) return;

            if (e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                LockAllOpenVaultsSynchronously(true);
                return;
            }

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
                LockAllOpenVaultsSynchronously(true);
                if (_openSessions.Count > 0)
                {
                    e.Cancel = true;
                }
            }
            else
            {
                foreach (var s in _openSessions.Values) s.Dispose();
                _openSessions.Clear();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.SessionEnding -= SystemEvents_SessionEnding;
                SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
                SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
                if (_watchTimer != null) _watchTimer.Dispose();
                if (_headerIconBmp != null) _headerIconBmp.Dispose();
                if (_rowMenu != null) _rowMenu.Dispose();
                if (_backupMenu != null) _backupMenu.Dispose();
                foreach (var s in _openSessions.Values) s.Dispose();
                _openSessions.Clear();
            }
            base.Dispose(disposing);
        }

        public static string GetPreferredDefaultShortcutFolder()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string dateien = Path.Combine(userProfile, "Dateien");
            if (Directory.Exists(dateien)) return dateien;
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            if (bytes < 1024L * 1024L * 1024L) return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
            return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.00") + " GB";
        }
    }
}
