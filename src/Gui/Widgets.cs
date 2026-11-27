using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    // Every pixel number in here goes through Theme.D() so the layout grows with
    // Windows display scaling. Fonts already do that by themselves.

    // =================================================================== buttons

    /// <summary>Flat rounded button. Primary ones are filled rose, the rest are outlined.</summary>
    internal class FlatButton : Control
    {
        private bool _hover, _down;
        public bool Primary;
        public bool Danger;

        public FlatButton(string text, bool primary)
        {
            Text = text;
            Primary = primary;
            Font = Theme.BodyBold;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = Theme.D(34);
            Width = TextRenderer.MeasureText(text, Font).Width + Theme.D(36);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        /// <summary>Change the label and resize to fit it.</summary>
        public void SetText(string text)
        {
            Text = text;
            Width = TextRenderer.MeasureText(text, Font).Width + Theme.D(36);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color edge = Danger ? Theme.Bad : Theme.Accent;
            const TextFormatFlags center = TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;

            if (!Enabled)
            {
                Theme.FillRounded(g, Theme.Card, r, 8);
                TextRenderer.DrawText(g, Text, Font, r, Theme.TextFaint, center);
                return;
            }

            if (Primary)
            {
                Color fill = _down ? Theme.AccentDeep : (_hover ? Theme.AccentSoft : edge);
                using (GraphicsPath p = Theme.Rounded(r, 8))
                using (LinearGradientBrush b = new LinearGradientBrush(r, fill, Color.FromArgb(Math.Max(0, fill.R - 60), fill.G / 2, fill.B), 0f))
                    g.FillPath(b, p);
                TextRenderer.DrawText(g, Text, Font, r, Color.White, center);
            }
            else
            {
                Theme.FillRounded(g, _down ? Theme.CardSelected : (_hover ? Theme.CardHover : Theme.Card), r, 8);
                using (GraphicsPath p = Theme.Rounded(r, 8))
                using (Pen pen = new Pen(_hover ? edge : Theme.Line))
                    g.DrawPath(pen, p);
                TextRenderer.DrawText(g, Text, Font, r, Danger ? Theme.Bad : Theme.Text, center);
            }
        }
    }

    /// <summary>Sidebar entry with a glyph from Segoe Fluent Icons / MDL2.</summary>
    internal sealed class NavButton : Control
    {
        private bool _hover;
        private bool _active;
        public string Glyph;
        public string Badge = "";
        private static readonly Font IconFont = Theme.IconFont;

        public NavButton(string glyph, string text)
        {
            Glyph = glyph;
            Text = text;
            Height = Theme.D(40);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public bool Active
        {
            get { return _active; }
            set { _active = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Sidebar);
            int s8 = Theme.D(8);
            Rectangle r = new Rectangle(s8, Theme.D(2), Width - s8 * 2, Height - Theme.D(4));
            if (_active) Theme.FillRounded(g, Theme.CardSelected, r, 8);
            else if (_hover) Theme.FillRounded(g, Theme.Card, r, 8);
            if (_active)
                Theme.FillRounded(g, Theme.Accent, new Rectangle(s8, Height / 2 - s8, Theme.D(3), Theme.D(16)), 1);

            Color fg = _active || _hover ? Theme.Text : Theme.TextDim;
            TextRenderer.DrawText(g, Glyph, IconFont, new Rectangle(Theme.D(20), 0, Theme.D(24), Height), _active ? Theme.AccentSoft : fg,
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Text, Theme.Body, new Rectangle(Theme.D(52), 0, Width - Theme.D(56), Height), fg,
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            if (Badge.Length > 0)
            {
                Size bs = TextRenderer.MeasureText(g, Badge, Theme.Tiny, Size.Empty, TextFormatFlags.NoPadding);
                int bw = bs.Width + Theme.D(10);
                Theme.Badge(g, Badge, Theme.Gold, Width - bw - Theme.D(18), (Height - Theme.D(16)) / 2);
            }
        }
    }

    // =================================================================== cards

    /// <summary>Rounded dark card. Children are laid out by whoever owns it.</summary>
    internal class Card : Panel
    {
        public string Heading = "";
        public string Glyph;                    // optional icon next to the heading
        public Color GlyphColor = Theme.AccentSoft;

        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Padding = new Padding(Theme.D(16), Theme.D(40), Theme.D(16), Theme.D(14));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);
            Theme.FillRounded(g, Theme.Card, new Rectangle(0, 0, Width - 1, Height - 1), 12);
            if (Glyph != null)
            {
                Rectangle tile = new Rectangle(Theme.D(14), Theme.D(10), Theme.D(24), Theme.D(24));
                Theme.FillRounded(g, Color.FromArgb(38, GlyphColor), tile, 6);
                TextRenderer.DrawText(g, Glyph, Theme.IconFontSmall, tile, GlyphColor,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            if (Heading.Length > 0)
                TextRenderer.DrawText(g, Heading.ToUpperInvariant(), Theme.Tiny, new Point(HeadingX, Theme.D(16)), Theme.TextFaint, TextFormatFlags.NoPrefix);
            PaintBody(g);
        }

        /// <summary>Where the heading text starts (after the icon, if any).</summary>
        protected int HeadingX
        {
            get { return Glyph != null ? Theme.D(46) : Theme.D(16); }
        }

        protected virtual void PaintBody(Graphics g) { }
    }

    /// <summary>A card that shows one big number with a label and an optional bar.</summary>
    internal sealed class StatCard : Card
    {
        public string Value = "-";
        public string Sub = "";
        public double Fraction = -1;     // < 0 hides the bar
        public Color BarColor = Theme.Accent;

        public void Set(string value, string sub, double fraction)
        {
            Value = value;
            Sub = sub;
            Fraction = fraction;
            Invalidate();
        }

        protected override void PaintBody(Graphics g)
        {
            int s16 = Theme.D(16);
            Size big = TextRenderer.MeasureText(g, "Ag", Theme.Big);
            int valueY = Theme.D(30);
            TextRenderer.DrawText(g, Value, Theme.Big, new Rectangle(Theme.D(12), valueY, Width - Theme.D(24), big.Height), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            int subY = valueY + big.Height;
            int subBottom = Fraction >= 0 ? Height - Theme.D(24) : Height - Theme.D(8);
            TextRenderer.DrawText(g, Sub, Theme.Small, new Rectangle(s16, subY, Width - s16 * 2, Math.Max(0, subBottom - subY)), Theme.TextDim,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            if (Fraction >= 0)
            {
                Rectangle track = new Rectangle(s16, Height - Theme.D(20), Width - s16 * 2, Theme.D(6));
                Theme.FillRounded(g, Theme.Line, track, 3);
                int w = (int)(track.Width * Math.Max(0, Math.Min(1, Fraction)));
                if (w > track.Height) Theme.FillRounded(g, BarColor, new Rectangle(track.X, track.Y, w, track.Height), 3);
            }
        }
    }

    /// <summary>Rolling line graph for the live CPU/RAM readout on the dashboard.</summary>
    internal sealed class Sparkline : Card
    {
        private readonly List<float> _a = new List<float>();
        private readonly List<float> _b = new List<float>();
        public string LabelA = "CPU", LabelB = "RAM";
        public int Capacity = 90;

        public void Push(float a, float b)
        {
            _a.Add(a); _b.Add(b);
            if (_a.Count > Capacity) { _a.RemoveAt(0); _b.RemoveAt(0); }
            Invalidate();
        }

        protected override void PaintBody(Graphics g)
        {
            int s16 = Theme.D(16);
            Rectangle area = new Rectangle(s16, Theme.D(40), Width - s16 * 2, Height - Theme.D(56));
            using (Pen grid = new Pen(Theme.Line))
                for (int i = 0; i <= 4; i++)
                {
                    int y = area.Y + area.Height * i / 4;
                    g.DrawLine(grid, area.X, y, area.Right, y);
                }
            DrawSeries(g, area, _b, Theme.Gold);
            DrawSeries(g, area, _a, Theme.Accent);

            string la = LabelA + "  " + (_a.Count > 0 ? Math.Round(_a[_a.Count - 1]) + "%" : "-");
            string lb = LabelB + "  " + (_b.Count > 0 ? Math.Round(_b[_b.Count - 1]) + "%" : "-");
            int x = Width - s16;
            Size sb = TextRenderer.MeasureText(lb, Theme.Small);
            x -= sb.Width;
            TextRenderer.DrawText(g, lb, Theme.Small, new Point(x, Theme.D(14)), Theme.Gold);
            Size sa = TextRenderer.MeasureText(la, Theme.Small);
            x -= sa.Width + Theme.D(8);
            TextRenderer.DrawText(g, la, Theme.Small, new Point(x, Theme.D(14)), Theme.AccentSoft);
        }

        private void DrawSeries(Graphics g, Rectangle area, List<float> s, Color c)
        {
            if (s.Count < 2) return;
            PointF[] pts = new PointF[s.Count];
            for (int i = 0; i < s.Count; i++)
            {
                float x = area.Right - (s.Count - 1 - i) * (area.Width / (float)(Capacity - 1));
                float y = area.Bottom - area.Height * Math.Max(0, Math.Min(100, s[i])) / 100f;
                pts[i] = new PointF(x, y);
            }
            using (GraphicsPath fill = new GraphicsPath())
            {
                fill.AddLines(pts);
                fill.AddLine(pts[pts.Length - 1], new PointF(pts[pts.Length - 1].X, area.Bottom));
                fill.AddLine(new PointF(pts[pts.Length - 1].X, area.Bottom), new PointF(pts[0].X, area.Bottom));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(28, c)))
                    g.FillPath(b, fill);
            }
            using (Pen p = new Pen(c, 1.8f * Theme.Scale))
                g.DrawLines(p, pts);
        }
    }

    /// <summary>Thin progress bar for batch runs. Fraction &lt; 0 hides it.</summary>
    internal sealed class ThinProgress : Control
    {
        private double _f = -1;

        public ThinProgress()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Height = Theme.D(3);
        }

        public double Fraction
        {
            get { return _f; }
            set { _f = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Sidebar);
            if (_f < 0) return;
            int w = (int)(Width * Math.Max(0, Math.Min(1, _f)));
            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Height), Theme.AccentDeep, Theme.AccentSoft, 0f))
                e.Graphics.FillRectangle(b, 0, 0, w, Height);
        }
    }

    // =================================================================== switch list

    internal enum RowMode
    {
        Switch,     // on/off toggle
        Button,     // one-off action
        Check,      // tick box, for picking your own set
        Info        // nothing to click, just shows text
    }

    internal sealed class Row
    {
        public string Title = "";
        public string Subtitle = "";
        public string Right = "";           // small text left of the control (sizes, counts)
        public List<KeyValuePair<string, Color>> Badges = new List<KeyValuePair<string, Color>>();
        public RowMode Mode = RowMode.Switch;
        public string ButtonText = "Run";
        public string Glyph;                // optional icon tile on the left (category icon)
        public Color GlyphColor = Theme.AccentSoft;
        public bool On;                     // switch state, or ticked in Check mode
        public bool Busy;
        public bool Locked;                 // can't be switched off again (irreversible)
        public bool Disabled;
        public object Tag;
        internal float Knob;                // 0..1, animated toward On

        public Row Badge(string text, Color c)
        {
            Badges.Add(new KeyValuePair<string, Color>(text, c));
            return this;
        }
    }

    /// <summary>
    /// Owner-drawn list of rows with switches. A few hundred child controls would
    /// make WinForms crawl, so this paints only what's on screen and hit-tests
    /// by hand.
    /// </summary>
    internal sealed class SwitchList : Panel
    {
        public static readonly int RowHeight = Theme.D(62);
        private static readonly int Edge = Theme.D(4);
        private List<Row> _rows = new List<Row>();
        private int _hover = -1;
        private int _selected = -1;
        private readonly Timer _anim;
        private int _spin;

        public event Action<Row> Toggled;
        public event Action<Row> Clicked;
        public event Action<Row> Selected;
        public event Action<Row> Ticked;
        public string Empty = "Nothing here.";

        public SwitchList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Bg;
            AutoScroll = true;
            _anim = new Timer();
            _anim.Interval = 16;
            _anim.Tick += delegate { Step(); };
            _anim.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkScrollbars(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _anim.Dispose();
            base.Dispose(disposing);
        }

        public List<Row> Rows
        {
            get { return _rows; }
        }

        /// <summary>Replace the rows. keepScroll leaves the scroll position alone (for refreshes).</summary>
        public void SetRows(List<Row> rows, bool keepScroll)
        {
            Point scroll = AutoScrollPosition;
            _rows = rows ?? new List<Row>();
            for (int i = 0; i < _rows.Count; i++) _rows[i].Knob = _rows[i].On ? 1f : 0f;
            _hover = -1;
            _selected = -1;
            AutoScrollMinSize = new Size(0, _rows.Count * RowHeight + Edge * 2);
            AutoScrollPosition = keepScroll ? new Point(-scroll.X, -scroll.Y) : Point.Empty;
            Invalidate();
        }

        public void SetRows(List<Row> rows)
        {
            SetRows(rows, false);
        }

        private void Step()
        {
            if (!Visible) return;
            bool moving = false;
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                float target = r.On ? 1f : 0f;
                if (Math.Abs(r.Knob - target) > 0.01f)
                {
                    r.Knob += (target - r.Knob) * 0.28f;
                    moving = true;
                }
                else r.Knob = target;
                if (r.Busy) moving = true;
            }
            if (moving)
            {
                _spin++;
                Invalidate();
            }
        }

        private int Offset { get { return AutoScrollPosition.Y; } }

        private int IndexAt(int y)
        {
            int local = y - Offset - Edge;
            if (local < 0) return -1;
            int i = local / RowHeight;
            return i < _rows.Count ? i : -1;
        }

        private Rectangle RowRect(int i)
        {
            return new Rectangle(Edge, Edge + i * RowHeight + Offset, ClientSize.Width - Edge * 2, RowHeight - Theme.D(6));
        }

        private Rectangle ControlRect(Row r, Rectangle row)
        {
            if (r.Mode == RowMode.Button)
            {
                int w = Math.Max(Theme.D(64), TextRenderer.MeasureText(r.ButtonText, Theme.BodyBold).Width + Theme.D(24));
                int h = Theme.D(28);
                return new Rectangle(row.Right - w - Theme.D(16), row.Y + (row.Height - h) / 2, w, h);
            }
            if (r.Mode == RowMode.Check)
            {
                int s = Theme.D(20);
                return new Rectangle(row.X + Theme.D(14), row.Y + (row.Height - s) / 2, s, s);
            }
            int sw = Theme.D(44), sh = Theme.D(22);
            return new Rectangle(row.Right - sw - Theme.D(16), row.Y + (row.Height - sh) / 2, sw, sh);
        }

        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = IndexAt(e.Y);
            if (i != _hover) { _hover = i; Invalidate(); }
            bool hand = false;
            if (i >= 0 && !_rows[i].Disabled)
            {
                Row r = _rows[i];
                hand = r.Mode == RowMode.Check || (r.Mode != RowMode.Info && ControlRect(r, RowRect(i)).Contains(e.Location));
            }
            Cursor = hand ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int i = IndexAt(e.Y);
            if (i < 0) { base.OnMouseDown(e); return; }
            Row r = _rows[i];
            _selected = i;
            Invalidate();
            if (Selected != null) Selected(r);

            if (e.Button == MouseButtons.Left && !r.Busy && !r.Disabled)
            {
                if (r.Mode == RowMode.Check)
                {
                    // the whole row is the tick box target - much easier to hit
                    r.On = !r.On;
                    if (Ticked != null) Ticked(r);
                }
                else if (ControlRect(r, RowRect(i)).Contains(e.Location))
                {
                    if (r.Mode == RowMode.Switch && !(r.On && r.Locked))
                    {
                        if (Toggled != null) Toggled(r);
                    }
                    else if (r.Mode == RowMode.Button)
                    {
                        if (Clicked != null) Clicked(r);
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_rows.Count == 0)
            {
                TextRenderer.DrawText(g, Empty, Theme.Body, ClientRectangle, Theme.TextFaint,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }

            int first = Math.Max(0, (-Offset) / RowHeight - 1);
            int last = Math.Min(_rows.Count - 1, (-Offset + ClientSize.Height) / RowHeight + 1);
            for (int i = first; i <= last; i++) PaintRow(g, i);
        }

        private void PaintRow(Graphics g, int i)
        {
            Row r = _rows[i];
            Rectangle rr = RowRect(i);
            bool checkedRow = r.Mode == RowMode.Check && r.On;
            Color bg = i == _selected || checkedRow ? Theme.CardSelected : (i == _hover ? Theme.CardHover : Theme.Card);
            Theme.FillRounded(g, bg, rr, 10);

            Rectangle ctl = ControlRect(r, rr);
            int s12 = Theme.D(12), s16 = Theme.D(16);
            int x = r.Mode == RowMode.Check ? ctl.Right + s12 : rr.X + s16;
            if (r.Glyph != null)
            {
                int tile = Theme.D(34);
                Rectangle tr = new Rectangle(x, rr.Y + (rr.Height - tile) / 2, tile, tile);
                Theme.FillRounded(g, Color.FromArgb(r.Disabled ? 14 : 30, r.GlyphColor), tr, 8);
                TextRenderer.DrawText(g, r.Glyph, Theme.IconFontSmall, tr, r.Disabled ? Theme.TextFaint : r.GlyphColor,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                x = tr.Right + s12;
            }
            int textRight = r.Mode == RowMode.Info || r.Mode == RowMode.Check ? rr.Right - s16 : ctl.X - s12;
            if (r.Right.Length > 0)
            {
                Size rs = TextRenderer.MeasureText(r.Right, Theme.Small);
                textRight -= rs.Width;
                TextRenderer.DrawText(g, r.Right, Theme.Small, new Rectangle(textRight, rr.Y, rs.Width, rr.Height),
                    Theme.TextDim, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                textRight -= s12;
            }

            // title on the first line, badges trailing it, subtitle underneath
            Size ts = TextRenderer.MeasureText(g, r.Title, Theme.BodyBold, Size.Empty, TextFormatFlags.NoPadding);
            Size ss = TextRenderer.MeasureText(g, "Ag", Theme.Small, Size.Empty, TextFormatFlags.NoPadding);
            int gap = Theme.D(4);
            int top = rr.Y + (rr.Height - ts.Height - gap - ss.Height) / 2;
            Color titleColor = r.Disabled ? Theme.TextFaint : Theme.Text;
            int titleW = Math.Min(ts.Width, Math.Max(Theme.D(40), textRight - x - Theme.D(140)));
            TextRenderer.DrawText(g, r.Title, Theme.BodyBold, new Rectangle(x, top, titleW + Theme.D(2), ts.Height), titleColor,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int bx = x + titleW + Theme.D(8);
            int by = top + (ts.Height - Theme.D(16)) / 2;
            for (int b = 0; b < r.Badges.Count && bx < textRight - Theme.D(40); b++)
                bx += Theme.Badge(g, r.Badges[b].Key, r.Badges[b].Value, bx, by) + gap;

            TextRenderer.DrawText(g, r.Subtitle, Theme.Small, new Rectangle(x, top + ts.Height + gap, Math.Max(10, textRight - x), ss.Height + 2),
                Theme.TextDim, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            if (r.Mode == RowMode.Info) return;
            if (r.Busy) { PaintSpinner(g, ctl); return; }
            if (r.Mode == RowMode.Button) PaintButton(g, r, ctl, i == _hover);
            else if (r.Mode == RowMode.Check) PaintCheck(g, r, ctl);
            else PaintSwitch(g, r, ctl);
        }

        private void PaintSwitch(Graphics g, Row r, Rectangle c)
        {
            float k = r.Knob;
            Color on = r.Locked ? Theme.TextFaint : Theme.Accent;
            Color track = r.Disabled ? Theme.Line : Blend(Theme.Line, on, k);
            Theme.FillRounded(g, track, c, c.Height);
            int pad = Theme.D(3);
            int d = c.Height - pad * 2;
            int kx = c.X + pad + (int)((c.Width - d - pad * 2) * k);
            using (SolidBrush b = new SolidBrush(r.Disabled ? Theme.TextFaint : Color.White))
                g.FillEllipse(b, kx, c.Y + pad, d, d);
        }

        private static void PaintCheck(Graphics g, Row r, Rectangle c)
        {
            if (r.On)
            {
                Theme.FillRounded(g, Theme.Accent, c, 5);
                using (Pen p = new Pen(Color.White, 2f * Theme.Scale))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(c.X + c.Width * 0.25f, c.Y + c.Height * 0.52f),
                        new PointF(c.X + c.Width * 0.43f, c.Y + c.Height * 0.70f),
                        new PointF(c.X + c.Width * 0.76f, c.Y + c.Height * 0.32f)
                    });
                }
            }
            else
            {
                using (GraphicsPath path = Theme.Rounded(c, 5))
                using (Pen p = new Pen(r.Disabled ? Theme.Line : Theme.TextFaint, 1.5f * Theme.Scale))
                    g.DrawPath(p, path);
            }
        }

        private static void PaintButton(Graphics g, Row r, Rectangle c, bool hover)
        {
            Theme.FillRounded(g, r.Disabled ? Theme.Line : (hover ? Theme.Accent : Theme.CardSelected), c, 8);
            TextRenderer.DrawText(g, r.ButtonText, Theme.BodyBold, c, r.Disabled ? Theme.TextFaint : Color.White,
                TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void PaintSpinner(Graphics g, Rectangle c)
        {
            int cx = c.X + c.Width / 2, cy = c.Y + c.Height / 2;
            float rad = Theme.D(8), dot = Theme.D(4);
            for (int i = 0; i < 8; i++)
            {
                double a = (i + _spin / 3.0) * Math.PI / 4;
                int alpha = 40 + (i * 215 / 7);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, Theme.AccentSoft)))
                    g.FillEllipse(b, (float)(cx + Math.Cos(a) * rad - dot / 2), (float)(cy + Math.Sin(a) * rad - dot / 2), dot, dot);
            }
        }

        private static Color Blend(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }

    // =================================================================== misc

    /// <summary>Text box that matches the dark theme, with a placeholder.</summary>
    internal sealed class SearchBox : TextBox
    {
        private const int EM_SETCUEBANNER = 0x1501;

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private readonly string _cue;

        public SearchBox(string cue)
        {
            _cue = cue;
            BorderStyle = BorderStyle.FixedSingle;
            BackColor = Theme.Card;
            ForeColor = Theme.Text;
            Font = Theme.Body;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SendMessage(Handle, EM_SETCUEBANNER, (IntPtr)1, _cue);
        }
    }
}
