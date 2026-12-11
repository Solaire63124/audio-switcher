using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AudioSwitcher
{
    /// <summary>
    /// A single reusable notification card. Unlike Windows balloon tips (which
    /// queue and have a system-controlled lifetime), this card updates in place:
    /// rapid device switches always show the latest state immediately.
    /// </summary>
    internal sealed class ToastForm : Form
    {
        private const int ToastWidth = 420;
        private const int ToastHeight = 96;
        private const double FadeStep = 0.18;

        private static ToastForm _instance;

        private readonly Timer _timer;
        private readonly Font _titleFont;
        private readonly Font _messageFont;

        private string _title;
        private string _message;
        private ToolTipIcon _icon;
        private int _phase; // 0 hidden, 1 fade in, 2 hold, 3 fade out
        private DateTime _holdUntil;

        public static Icon AppIcon;

        private ToastForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(ToastWidth, ToastHeight);
            BackColor = Color.FromArgb(30, 30, 34);
            DoubleBuffered = true;
            Opacity = 0;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            _timer = new Timer { Interval = 15 };
            _timer.Tick += OnTick;
            _titleFont = new Font("Segoe UI", 9F);
            _messageFont = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        public static void ShowToast(string title, string message, ToolTipIcon icon)
        {
            if (_instance == null || _instance.IsDisposed)
            {
                _instance = new ToastForm();
            }
            _instance.ShowInternal(title, message, icon);
        }

        public static void DisposeInstance()
        {
            if (_instance != null && !_instance.IsDisposed)
            {
                _instance.Dispose();
                _instance = null;
            }
        }

        private void ShowInternal(string title, string message, ToolTipIcon icon)
        {
            _title = title;
            _message = message;
            _icon = icon;

            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Left = area.Right - Width - 16;
            Top = area.Bottom - Height - 16;

            if (Visible)
            {
                // Already on screen: update the text immediately and keep it
                // visible. No queue, no fade-out/in flicker.
                _phase = 2;
                _holdUntil = DateTime.UtcNow.AddMilliseconds(2400);
                Opacity = 1;
                Invalidate();
                BringToFront();
                return;
            }

            Opacity = 0;
            _phase = 1;
            Show();
            _timer.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_phase == 1)
            {
                Opacity = Math.Min(1.0, Opacity + FadeStep);
                if (Opacity >= 1.0)
                {
                    _phase = 2;
                    _holdUntil = DateTime.UtcNow.AddMilliseconds(2400);
                }
            }
            else if (_phase == 2)
            {
                if (DateTime.UtcNow >= _holdUntil)
                {
                    _phase = 3;
                }
            }
            else if (_phase == 3)
            {
                Opacity = Math.Max(0.0, Opacity - FadeStep);
                if (Opacity <= 0.0)
                {
                    _timer.Stop();
                    _phase = 0;
                    Hide();
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = RoundedRect(bounds, 12))
            using (var brush = new LinearGradientBrush(bounds, Color.FromArgb(38, 38, 44), Color.FromArgb(23, 23, 27), 90f))
            {
                g.FillPath(brush, path);
                using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), 1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            if (AppIcon != null)
            {
                g.DrawIcon(AppIcon, new Rectangle(16, 30, 36, 36));
            }

            var titleRect = new Rectangle(64, 14, Width - 84, 20);
            TextRenderer.DrawText(g, _title ?? string.Empty, _titleFont, titleRect,
                Color.FromArgb(158, 160, 170),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var messageRect = new Rectangle(64, 34, Width - 84, 46);
            TextRenderer.DrawText(g, _message ?? string.Empty, _messageFont, messageRect,
                Color.White,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);

            Color dot;
            if (_icon == ToolTipIcon.Error) dot = Color.FromArgb(239, 68, 68);
            else if (_icon == ToolTipIcon.Warning) dot = Color.FromArgb(245, 158, 11);
            else if (_icon == ToolTipIcon.Info) dot = Color.FromArgb(96, 165, 250);
            else dot = Color.FromArgb(120, 130, 145);
            using (var brush = new SolidBrush(dot))
            {
                g.FillEllipse(brush, Width - 22, 18, 7, 7);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            using (GraphicsPath path = RoundedRect(new Rectangle(0, 0, Width, Height), 12))
            {
                Region = new Region(path);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            _timer.Stop();
            _phase = 0;
            Hide();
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

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                _titleFont.Dispose();
                _messageFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
