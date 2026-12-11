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
    public partial class MainForm : Form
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
