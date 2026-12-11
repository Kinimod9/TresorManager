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
    }
}
