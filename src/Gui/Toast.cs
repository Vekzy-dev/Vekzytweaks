using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// Small notification that slides up in the bottom-right corner of the app,
    /// stays a few seconds and fades away. For "done" messages that don't need a
    /// dialog in your face. Click it to dismiss early.
    /// </summary>
    internal sealed class Toast : Form
    {
        private static readonly List<Toast> Open = new List<Toast>();

        private readonly Form _owner;
        private readonly string _title, _body;
        private readonly Color _tint;
        private readonly Timer _timer = new Timer();
        private int _age;                 // ticks of 15 ms
        private int _targetY;
        private Action _action;
        private bool _extended;
        private const int Life = 230;     // ~3.5 s

        public static void Show(Form owner, string title, string body, Color tint)
        {
            Show(owner, title, body, tint, null);
        }

        /// <summary>A toast that does something when clicked (e.g. restart Explorer).</summary>
        public static void Show(Form owner, string title, string body, Color tint, Action onClick)
        {
            if (owner == null || owner.IsDisposed || !owner.Visible) return;
            Toast t = new Toast(owner, title, body, tint);
            t._action = onClick;
            Open.Add(t);
            t.Restack();
            t.Show(owner);
        }

        public static void Good(Form owner, string title, string body) { Show(owner, title, body, Theme.Good); }
        public static void Info(Form owner, string title, string body) { Show(owner, title, body, Theme.Accent); }
        public static void Warn(Form owner, string title, string body) { Show(owner, title, body, Theme.Gold); }

        private Toast(Form owner, string title, string body, Color tint)
        {
            _owner = owner;
            _title = title;
            _body = body ?? "";
            _tint = tint;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.CardHover;
            DoubleBuffered = true;
            Opacity = 0;
            Cursor = Cursors.Hand;

            int w = Theme.D(330);
            Size bs = TextRenderer.MeasureText(_body, Theme.Small, new Size(w - Theme.D(58), 1000), TextFormatFlags.WordBreak);
            int h = Theme.D(14) + TextRenderer.MeasureText(_title, Theme.BodyBold).Height + (_body.Length > 0 ? bs.Height + Theme.D(4) : 0) + Theme.D(14);
            Size = new Size(w, Math.Max(Theme.D(54), h));

            _timer.Interval = 15;
            _timer.Tick += delegate { Step(); };
            _timer.Start();
            Click += delegate
            {
                Action a = _action;
                _action = null;
                if (_age < Life) _age = Life;
                if (a != null) a();
            };
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }     // never steal focus from what you're doing
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;    // CS_DROPSHADOW
                cp.ExStyle |= 0x08000000;       // WS_EX_NOACTIVATE
                return cp;
            }
        }

        /// <summary>Newest at the bottom, older ones pushed up above it.</summary>
        private void Restack()
        {
            Rectangle area = _owner.RectangleToScreen(_owner.ClientRectangle);
            int y = area.Bottom - Theme.D(44);
            for (int i = Open.Count - 1; i >= 0; i--)
            {
                Toast t = Open[i];
                y -= t.Height;
                t._targetY = y;
                if (t._age == 0) t.Location = new Point(area.Right - t.Width - Theme.D(20), y + Theme.D(18));
                y -= Theme.D(8);
            }
        }

        private void Step()
        {
            _age++;
            if (_age < 12) Opacity = _age / 12.0;
            else if (_age > Life) Opacity = Math.Max(0, 1 - (_age - Life) / 18.0);
            // ease toward the target slot (new ones slide up, old ones move up)
            int dy = _targetY - Top;
            if (dy != 0) Top += dy / 3 != 0 ? dy / 3 : Math.Sign(dy);
            // toasts you can click stay up a second longer, once
            if (_action != null && !_extended && _age == Life - 1) { _extended = true; _age = Life - 60; }
            if (_age > Life + 18)
            {
                _timer.Stop();
                Open.Remove(this);
                Close();
                if (Open.Count > 0) Open[0].Restack();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.CardHover);
            using (Pen p = new Pen(Theme.Line)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            using (SolidBrush b = new SolidBrush(_tint)) g.FillRectangle(b, 0, 0, Theme.D(3), Height);

            int dot = Theme.D(26);
            Rectangle ic = new Rectangle(Theme.D(14), Theme.D(14), dot, dot);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(40, _tint))) g.FillEllipse(b, ic);
            string glyph = _tint == Theme.Good ? "\uE73E" : _tint == Theme.Gold ? "\uE7BA" : "\uE946";   // check / warning / info
            TextRenderer.DrawText(g, glyph, Theme.IconFontSmall, ic, _tint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int x = Theme.D(50), w = Width - x - Theme.D(12);
            Size ts = TextRenderer.MeasureText(_title, Theme.BodyBold);
            TextRenderer.DrawText(g, _title, Theme.BodyBold, new Rectangle(x, Theme.D(14), w, ts.Height), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (_body.Length > 0)
                TextRenderer.DrawText(g, _body, Theme.Small, new Rectangle(x, Theme.D(14) + ts.Height + Theme.D(2), w, Height),
                    Theme.TextDim, TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }
}
