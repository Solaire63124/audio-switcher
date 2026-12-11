using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace AudioSwitcher
{
    /// <summary>Popup device picker shown by the picker hotkey / left click on the tray icon.</summary>
    internal sealed class PickerForm : Form
    {
        private const int FormWidth = 440;
        private const int HeaderHeight = 48;
        private const int RowHeight = 52;
        private const int FooterHeight = 30;
        private const int MaxRows = 8;

        private readonly ListBox _list;
        private readonly List<PickerItem> _items = new List<PickerItem>();
        private readonly Font _titleFont = new Font("Segoe UI", 11.5F, FontStyle.Bold);
        private readonly Font _nameFont = new Font("Segoe UI", 10F);
        private readonly Font _subFont = new Font("Segoe UI", 8.5F);
        private readonly Font _starFont = new Font("Segoe UI Symbol", 11F);
        private readonly Font _badgeFont = new Font("Segoe UI", 8F);
        private readonly Font _hintFont = new Font("Segoe UI", 8F);

        private int _rowCount = 1;

        public PickerForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.White;
            DoubleBuffered = true;
            KeyPreview = true;
            Width = FormWidth;
            Height = HeaderHeight + RowHeight + FooterHeight + 8;

            _list = new ListBox
            {
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = RowHeight,
                IntegralHeight = false,
                Font = _nameFont,
                BackColor = Color.White,
                Left = 8,
                Top = HeaderHeight - 2,
                Width = FormWidth - 16,
                Height = RowHeight
            };
            _list.DrawItem += DrawItem;
            _list.DoubleClick += delegate { ChooseSelected(); };
            _list.SelectedIndexChanged += delegate { Invalidate(); };
            Controls.Add(_list);

            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        public event Action<AudioDevice> DeviceChosen;
        public event Action<AudioDevice> FavoriteToggleRequested;

        public void UpdateContent(List<AudioDevice> devices, IList<FavoriteDevice> favorites, string currentId)
        {
            string previousId = null;
            if (_list.SelectedItem is PickerItem previous)
            {
                previousId = previous.Device.Id;
            }

            _items.Clear();

            var all = devices.ToList();
            var active = all.Where(d => d.Active).ToList();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int favoriteIndex = 0;

            foreach (FavoriteDevice favorite in favorites)
            {
                AudioDevice device = FavoriteDevices.Resolve(favorite, all);
                if (device != null && (device.Active || device.IsBluetooth) && used.Add(device.Id))
                {
                    _items.Add(new PickerItem(device, true, favoriteIndex,
                        device.Active && string.Equals(device.Id, currentId, StringComparison.OrdinalIgnoreCase)));
                    favoriteIndex++;
                }
            }

            foreach (AudioDevice device in active)
            {
                if (used.Add(device.Id))
                {
                    _items.Add(new PickerItem(device, false, -1,
                        string.Equals(device.Id, currentId, StringComparison.OrdinalIgnoreCase)));
                }
            }

            _rowCount = Math.Max(1, Math.Min(MaxRows, _items.Count));
            Height = HeaderHeight + _rowCount * RowHeight + FooterHeight + 8;
            _list.Height = _rowCount * RowHeight;
            _list.Top = HeaderHeight - 2;

            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (PickerItem item in _items)
            {
                _list.Items.Add(item);
            }
            _list.EndUpdate();

            int index = 0;
            if (previousId != null)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    if (string.Equals(_items[i].Device.Id, previousId, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }
            }
            if (_list.Items.Count > 0)
            {
                _list.SelectedIndex = Math.Min(index, _list.Items.Count - 1);
            }

            using (GraphicsPath path = RoundedRect(new Rectangle(0, 0, Width, Height), 14))
            {
                Region = new Region(path);
            }
            Invalidate();
        }

        public void ShowAtTray()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Left = area.Right - Width - 12;
            Top = area.Bottom - Height - 12;
            Show();
            Activate();
            _list.Focus();
            if (_list.Items.Count > 0 && _list.SelectedIndex < 0)
            {
                _list.SelectedIndex = 0;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = RoundedRect(bounds, 14))
            using (var fill = new SolidBrush(Color.White))
            using (var pen = new Pen(Color.FromArgb(210, 214, 222)))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(g, "切换音频输出", _titleFont, new Rectangle(16, 10, 260, 26),
                Color.FromArgb(24, 28, 35), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            using (var line = new Pen(Color.FromArgb(238, 240, 244)))
            {
                g.DrawLine(line, 1, HeaderHeight - 4, Width - 2, HeaderHeight - 4);
            }

            string hint = _items.Count == 0
                ? "没有可用的输出设备"
                : "↑↓ 选择   Enter 切换   Space 收藏   Esc 关闭";
            TextRenderer.DrawText(g, hint, _hintFont,
                new Rectangle(16, Height - FooterHeight + 4, Width - 32, 20),
                Color.FromArgb(130, 136, 148), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        private void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _items.Count) return;

            PickerItem item = _items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color back = selected ? Color.FromArgb(37, 99, 235) : Color.White;
            Color primary = selected ? Color.White : Color.FromArgb(28, 32, 38);
            Color secondary = selected ? Color.FromArgb(219, 229, 250) : Color.FromArgb(120, 126, 138);

            using (var brush = new SolidBrush(back))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            if (item.IsFavorite)
            {
                TextRenderer.DrawText(e.Graphics, "★", _starFont,
                    new Rectangle(10, e.Bounds.Top + 12, 22, 28),
                    selected ? Color.White : Color.FromArgb(245, 158, 11),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            int badgeWidth = item.IsCurrent ? 46 : 0;
            var nameRect = new Rectangle(38, e.Bounds.Top + 5, e.Bounds.Width - 50 - badgeWidth, 24);
            TextRenderer.DrawText(e.Graphics, item.Device.Name, _nameFont, nameRect, primary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            string subtitle = item.Device.Description;
            if (!item.Device.Active)
            {
                subtitle = "未连接 · 点击连接";
            }
            else
            {
                bool descriptionIsUseful = !string.IsNullOrWhiteSpace(subtitle) &&
                    item.Device.Name.IndexOf(subtitle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    subtitle.IndexOf(item.Device.Name, StringComparison.OrdinalIgnoreCase) < 0;
                if (!descriptionIsUseful)
                {
                    subtitle = item.IsFavorite
                        ? "收藏顺序 " + (item.FavoriteIndex + 1)
                        : "点击切换";
                }
            }

            TextRenderer.DrawText(e.Graphics, subtitle, _subFont,
                new Rectangle(38, e.Bounds.Top + 27, e.Bounds.Width - 50 - badgeWidth, 20), secondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            if (item.IsCurrent)
            {
                var badge = new Rectangle(e.Bounds.Right - 56, e.Bounds.Top + 15, 44, 20);
                using (GraphicsPath path = RoundedRect(badge, 10))
                using (var brush = new SolidBrush(selected ? Color.FromArgb(255, 255, 255) : Color.FromArgb(232, 240, 254)))
                {
                    e.Graphics.FillPath(brush, path);
                }
                TextRenderer.DrawText(e.Graphics, "当前", _badgeFont, badge,
                    selected ? Color.FromArgb(37, 99, 235) : Color.FromArgb(37, 99, 235),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                Close();
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ChooseSelected();
                return;
            }

            if (e.KeyCode == Keys.Space)
            {
                e.SuppressKeyPress = true;
                PickerItem item = _list.SelectedItem as PickerItem;
                if (item != null && FavoriteToggleRequested != null)
                {
                    FavoriteToggleRequested(item.Device);
                }
                return;
            }

            base.OnKeyDown(e);
        }

        private void ChooseSelected()
        {
            PickerItem item = _list.SelectedItem as PickerItem;
            if (item == null) return;
            if (DeviceChosen != null)
            {
                DeviceChosen(item.Device);
            }
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _nameFont.Dispose();
                _subFont.Dispose();
                _starFont.Dispose();
                _badgeFont.Dispose();
                _hintFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private sealed class PickerItem
        {
            public PickerItem(AudioDevice device, bool isFavorite, int favoriteIndex, bool isCurrent)
            {
                Device = device;
                IsFavorite = isFavorite;
                FavoriteIndex = favoriteIndex;
                IsCurrent = isCurrent;
            }

            public AudioDevice Device { get; private set; }
            public bool IsFavorite { get; private set; }
            public int FavoriteIndex { get; private set; }
            public bool IsCurrent { get; private set; }

            public override string ToString()
            {
                return Device.Name;
            }
        }
    }
}
