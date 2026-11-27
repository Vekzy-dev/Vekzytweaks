using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// A small fake VekzyTweaks window drawn with the settings you're picking, so
    /// you can see a colour scheme before restarting the app into it.
    /// </summary>
    internal sealed class LookPreview : Card
    {
        private Look _look = Theme.Current.Copy();
        private Font _fHead = Theme.Heading, _fBold = Theme.BodyBold, _fSmall = Theme.Small;
        private string _fontFor = Theme.Current.Font;

        public LookPreview()
        {
            Heading = "Preview";
            Glyph = "\uE7B3";      // eye
        }

        public void Show(Look l)
        {
            _look = l.Copy();
            if (_fontFor != l.Font)
            {
                _fontFor = l.Font;
                _fHead = Theme.MakeFont(l.Font, 12f * Theme.Zoom, "Semibold");
                _fBold = Theme.MakeFont(l.Font, 9.75f * Theme.Zoom, "Semibold");
                _fSmall = Theme.MakeFont(l.Font, 8.25f * Theme.Zoom, "");
            }
            Invalidate();
        }

        private GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = Math.Min((int)(Theme.D(radius) * _look.RoundFactor) * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private void Fill(Graphics g, Color c, Rectangle r, int radius)
        {
            using (GraphicsPath p = Round(r, radius))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        protected override void PaintBody(Graphics g)
        {
            Colors c = _look.Compute();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle win = new Rectangle(Theme.D(16), Theme.D(44), Width - Theme.D(32), Height - Theme.D(60));
            Fill(g, c.Bg, win, 10);
            using (GraphicsPath clip = Round(win, 10))
            {
                Region keep = g.Clip;
                g.SetClip(clip, CombineMode.Intersect);

                // sidebar with the painted logo and three menu entries
                int sw = Math.Max(Theme.D(90), win.Width / 4);
                Rectangle side = new Rectangle(win.X, win.Y, sw, win.Height);
                using (SolidBrush b = new SolidBrush(c.Sidebar)) g.FillRectangle(b, side);
                if (_look.Glow)
                    Theme.Glow(g, new RectangleF(side.X - sw * 0.4f, side.Bottom - sw * 0.9f, sw * 1.6f, sw * 1.3f), c.Accent, 30);
                if (_look.Artwork == "Bloom")
                    Artwork.Draw(g, new RectangleF(side.X, side.Bottom - sw * 0.95f, sw, sw * 0.9f), _look, c, 120);
                else
                    Artwork.Draw(g, new RectangleF(side.Right - sw * 0.8f, side.Bottom - sw * 0.65f, sw * 1.1f, sw * 1.1f), _look, c, 26);
                Theme.DrawFlower(g, new RectangleF(side.X + Theme.D(8), side.Y + Theme.D(8), Theme.D(26), Theme.D(26)), c.Accent, c.Soft, c.Deep, 255);
                TextRenderer.DrawText(g, "Vekzy", _fBold, new Point(side.X + Theme.D(38), side.Y + Theme.D(13)), Theme.Text, TextFormatFlags.NoPadding);
                string[] nav = { "Dashboard", "Run tweaks", "All tweaks" };
                for (int i = 0; i < nav.Length; i++)
                {
                    Rectangle item = new Rectangle(side.X + Theme.D(6), side.Y + Theme.D(46) + i * Theme.D(28), sw - Theme.D(12), Theme.D(24));
                    if (i == 2)
                    {
                        Fill(g, c.Selected, item, 6);
                        using (SolidBrush b = new SolidBrush(c.Accent)) g.FillRectangle(b, item.X, item.Y + Theme.D(6), Theme.D(2), Theme.D(12));
                    }
                    TextRenderer.DrawText(g, nav[i], _fSmall, new Rectangle(item.X + Theme.D(10), item.Y, item.Width, item.Height),
                        i == 2 ? Theme.Text : Theme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }

                // content: header glow, title, two tweak rows and a button
                Rectangle body = new Rectangle(side.Right, win.Y, win.Right - side.Right, win.Height);
                if (_look.Glow)
                {
                    Theme.Glow(g, new RectangleF(body.X + body.Width * 0.45f, body.Y - Theme.D(50), body.Width * 0.7f, Theme.D(110)), c.Accent, 46);
                    Theme.Glow(g, new RectangleF(body.X + body.Width * 0.25f, body.Y - Theme.D(40), body.Width * 0.4f, Theme.D(80)), Theme.Gold, 18);
                }
                int x = body.X + Theme.D(14), y = body.Y + Theme.D(12);
                TextRenderer.DrawText(g, "All tweaks", _fHead, new Point(x, y), Theme.Text, TextFormatFlags.NoPadding);
                y += Theme.D(34);

                string[][] rows =
                {
                    new string[] { "Gaming", "\uE7FC", "Disable Game DVR capture", "1" },
                    new string[] { "Network", "\uE701", "Don't cache failed DNS lookups", "0" },
                    new string[] { "Privacy", "\uE72E", "Disable telemetry tasks", "1" },
                };
                int rh = Theme.D(40);
                foreach (string[] r in rows)
                {
                    if (y + rh > body.Bottom - Theme.D(50)) break;
                    Rectangle row = new Rectangle(x, y, body.Right - x - Theme.D(14), rh - Theme.D(6));
                    Fill(g, c.Card, row, 8);
                    Color ic = _look.ColorfulCategories ? Look.CategoryColor(r[0]) : c.Soft;
                    Rectangle tile = new Rectangle(row.X + Theme.D(8), row.Y + (row.Height - Theme.D(24)) / 2, Theme.D(24), Theme.D(24));
                    Fill(g, Color.FromArgb(34, ic), tile, 6);
                    TextRenderer.DrawText(g, r[1], Theme.IconFontSmall, tile, ic,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, r[2], _fSmall, new Rectangle(tile.Right + Theme.D(8), row.Y, row.Width - Theme.D(90), row.Height),
                        Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                    bool on = r[3] == "1";
                    Rectangle sw2 = new Rectangle(row.Right - Theme.D(44), row.Y + (row.Height - Theme.D(18)) / 2, Theme.D(34), Theme.D(18));
                    Fill(g, on ? c.Accent : c.Line, sw2, 9);
                    int k = Theme.D(14);
                    using (SolidBrush b = new SolidBrush(Color.White))
                        g.FillEllipse(b, on ? sw2.Right - k - Theme.D(2) : sw2.X + Theme.D(2), sw2.Y + Theme.D(2), k, k);
                    y += rh;
                }

                Rectangle btn = new Rectangle(x, body.Bottom - Theme.D(44), Theme.D(130), Theme.D(30));
                using (GraphicsPath p = Round(btn, 8))
                using (LinearGradientBrush b = new LinearGradientBrush(btn, c.Accent, Look.Mix(c.Accent, Color.Black, 0.35), 0f))
                    g.FillPath(b, p);
                TextRenderer.DrawText(g, "Optimize now", _fBold, btn, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                g.Clip = keep;
            }
            using (GraphicsPath p = Round(win, 10))
            using (Pen pen = new Pen(c.Line))
                g.DrawPath(pen, p);
        }
    }

    /// <summary>
    /// Appearance: accent colour (presets or any colour), background style,
    /// colourful categories, glow and artwork, corners, size, and the intro.
    /// Changes show in the preview straight away and apply after a restart.
    /// </summary>
    internal sealed class AppearancePage : Page
    {
        private readonly Look _saved = Theme.Current.Copy();
        private Look _pending = Theme.Current.Copy();

        private readonly Panel _left = new Panel();
        private readonly Card _font = new Card(), _art = new Card();
        private readonly List<FlatButton> _fontButtons = new List<FlatButton>(), _artButtons = new List<FlatButton>();
        private readonly List<string> _fontNames = new List<string>();
        private readonly FlatButton _moreFonts = new FlatButton("More fonts...", false);
        private readonly Label _sample = new Label();
        private readonly Card _accent = new Card(), _bg = new Card(), _style = new Card(), _corners = new Card(), _size = new Card(), _intro = new Card();
        private readonly LookPreview _preview = new LookPreview();
        private readonly List<Swatch> _swatches = new List<Swatch>();
        private readonly Swatch _custom;
        private readonly List<FlatButton> _bgButtons = new List<FlatButton>(), _cornerButtons = new List<FlatButton>(), _sizeButtons = new List<FlatButton>();
        private readonly SwitchList _toggles = new SwitchList();
        private readonly Row _rowColorful = new Row(), _rowGlow = new Row();
        private readonly CheckBox _playAtStart = new CheckBox();
        private readonly FlatButton _apply = new FlatButton("Apply and restart", true);
        private readonly FlatButton _reset = new FlatButton("Back to default", false);
        private readonly FlatButton _play = new FlatButton("Play intro now", false);
        private readonly Label _hex = new Label();

        private static readonly string[] Zooms = { "1", "1.15", "1.25", "1.5" };
        private static readonly string[] Corners = { "Sharp", "Rounded", "Extra round" };

        public AppearancePage(MainForm main) : base(main)
        {
            Title = "Appearance";
            Sub = "Make it yours. The preview updates as you click; Apply restarts the app into the new look (your tweaks aren't touched).";

            _left.AutoScroll = true;
            _left.BackColor = Theme.Bg;
            _left.HandleCreated += delegate { Theme.DarkScrollbars(_left); };
            Controls.Add(_left);
            Controls.Add(_preview);

            Setup(_accent, "Accent colour", "\uE790");
            Setup(_font, "Font", "\uE8D2");
            Setup(_art, "Sidebar picture", "\uEB9F");
            Setup(_bg, "Background", "\uE7F7");
            Setup(_style, "Colour and artwork", "\uE706");
            Setup(_corners, "Corners", "\uE71A");
            Setup(_size, "Interface size", "\uE8A3");
            Setup(_intro, "Intro", "\uE768");

            // accent: presets plus a colour wheel for anything else
            foreach (string name in Look.PresetNames)
            {
                string n = name;
                Swatch s = new Swatch(Look.PresetColor(name), name);
                s.Click += delegate { _pending.Accent = n; Changed(); };
                _swatches.Add(s);
                _accent.Controls.Add(s);
            }
            _custom = new Swatch(_pending.AccentColor, "Pick any colour...");
            _custom.Plus = true;
            _custom.Click += delegate { PickColour(); };
            _accent.Controls.Add(_custom);
            _hex.Font = Theme.Small;
            _hex.ForeColor = Theme.TextDim;
            _hex.BackColor = Theme.Card;
            _hex.AutoSize = true;
            _accent.Controls.Add(_hex);

            // fonts: each button is written in its own font, so you see it before picking
            foreach (string f in Look.FontPicks)
            {
                if (!Theme.FontInstalled(f)) continue;
                string ff = f;
                FlatButton fb = Choice(_font, _fontButtons, f, delegate { _pending.Font = ff; Changed(); });
                fb.Font = Theme.MakeFont(f, 9.75f * Theme.Zoom, "Semibold");
                fb.SetText(f.Replace("Segoe UI Variable Display", "Segoe Variable"));
                _fontNames.Add(f);
            }
            _moreFonts.Height = Theme.D(30);
            _moreFonts.Click += delegate { PickFont(); };
            _font.Controls.Add(_moreFonts);
            _sample.BackColor = Theme.Card;
            _sample.ForeColor = Theme.Text;
            _sample.AutoSize = false;
            _sample.UseMnemonic = false;
            _font.Controls.Add(_sample);

            string[] artLabels = { "Intro bloom", "Painted flower", "None" };
            for (int i = 0; i < Look.Artworks.Length; i++)
            {
                string a = Look.Artworks[i];
                Choice(_art, _artButtons, artLabels[i], delegate { _pending.Artwork = a; Changed(); });
            }

            foreach (string b in Look.Backgrounds)
            {
                string bb = b;
                FlatButton fb = Choice(_bg, _bgButtons, b, delegate { _pending.Background = bb; Changed(); });
            }
            for (int i = 0; i < Corners.Length; i++)
            {
                int ii = i;
                Choice(_corners, _cornerButtons, Corners[i], delegate { _pending.Roundness = ii; Changed(); });
            }
            foreach (string z in Zooms)
            {
                string zz = z;
                int pct = (int)Math.Round(double.Parse(z, System.Globalization.CultureInfo.InvariantCulture) * 100);
                Choice(_size, _sizeButtons, pct + "%", delegate { _pending.Zoom = zz; Changed(); });
            }

            // the two on/off options reuse the normal switch rows
            _rowColorful.Title = "Colourful categories";
            _rowColorful.Subtitle = "Every category gets its own colour instead of the accent";
            _rowColorful.Glyph = "\uE790";
            _rowColorful.GlyphColor = Look.CategoryColor("Network");
            _rowGlow.Title = "Glow and artwork";
            _rowGlow.Subtitle = "Soft colour behind titles and the big flower in the sidebar";
            _rowGlow.Glyph = "\uE706";
            _rowGlow.GlyphColor = Theme.Gold;
            _toggles.BackColor = Theme.Card;
            _toggles.AutoScroll = false;
            _toggles.SetRows(new List<Row> { _rowColorful, _rowGlow });
            _toggles.Toggled += delegate(Row r)
            {
                if (r == _rowColorful) _pending.ColorfulCategories = !_pending.ColorfulCategories;
                else _pending.Glow = !_pending.Glow;
                Changed();
            };
            _style.Controls.Add(_toggles);

            _playAtStart.Text = "Play it every time the app starts";
            _playAtStart.Checked = State.GetBool("ui.intro", true);
            _playAtStart.ForeColor = Theme.Text;
            _playAtStart.BackColor = Theme.Card;
            _playAtStart.Font = Theme.Body;
            _playAtStart.FlatStyle = FlatStyle.Flat;
            _playAtStart.AutoSize = true;
            _playAtStart.CheckedChanged += delegate { State.SetBool("ui.intro", _playAtStart.Checked); State.Save(); };
            _intro.Controls.Add(_playAtStart);
            _play.Height = Theme.D(30);
            _play.Click += delegate { PlayIntro(); };
            _intro.Controls.Add(_play);

            _apply.Click += delegate { _pending.Save(); Main.RestartApp(); };
            _reset.Click += delegate { _pending = new Look(); Changed(); };
            Controls.Add(_apply);
            Controls.Add(_reset);

            Changed();
        }

        private void Setup(Card c, string heading, string glyph)
        {
            c.Heading = heading;
            c.Glyph = glyph;
            c.GlyphColor = Theme.AccentSoft;
            _left.Controls.Add(c);
        }

        private FlatButton Choice(Card card, List<FlatButton> group, string text, EventHandler click)
        {
            FlatButton b = new FlatButton(text, false);
            b.Height = Theme.D(30);
            b.Click += click;
            group.Add(b);
            card.Controls.Add(b);
            return b;
        }

        private static void Mark(List<FlatButton> group, int selected)
        {
            for (int i = 0; i < group.Count; i++)
            {
                group[i].Primary = i == selected;
                group[i].Invalidate();
            }
        }

        /// <summary>Sync every control and the preview with the pending look.</summary>
        private void Changed()
        {
            bool preset = false;
            for (int i = 0; i < _swatches.Count; i++)
            {
                _swatches[i].Selected = string.Equals(Look.PresetNames[i], _pending.Accent, StringComparison.OrdinalIgnoreCase);
                preset |= _swatches[i].Selected;
                _swatches[i].Invalidate();
            }
            _custom.Selected = !preset;
            _custom.Color = _pending.AccentColor;
            _hex.Text = (preset ? _pending.Accent : "Custom") + "  " + Look.Hex(_pending.AccentColor);

            Mark(_bgButtons, Array.IndexOf(Look.Backgrounds, _pending.Background));
            Mark(_artButtons, Array.IndexOf(Look.Artworks, _pending.Artwork));
            int fi = _fontNames.IndexOf(_pending.Font);
            Mark(_fontButtons, fi);
            _moreFonts.Primary = fi < 0;
            _moreFonts.SetText(fi < 0 ? _pending.Font : "More fonts...");
            _moreFonts.Invalidate();
            Font old = _sample.Font;
            _sample.Font = Theme.MakeFont(_pending.Font, 11f * Theme.Zoom, "");
            _sample.Text = "The quick brown fox jumps over the lazy dog  0123456789";
            if (old != null && old != Theme.Body && old != Control.DefaultFont) old.Dispose();
            Mark(_cornerButtons, _pending.Roundness);
            Mark(_sizeButtons, Array.IndexOf(Zooms, _pending.Zoom));

            _rowColorful.On = _pending.ColorfulCategories;
            _rowGlow.On = _pending.Glow;
            _toggles.Invalidate();

            _preview.Show(_pending);
            bool dirty = !_pending.SameAs(_saved);
            _apply.Enabled = dirty;
            _apply.SetText(dirty ? "Apply and restart" : "This is your current look");
            DoLayout();
        }

        private void PickColour()
        {
            using (ColorDialog d = new ColorDialog())
            {
                d.FullOpen = true;
                d.AnyColor = true;
                d.Color = _pending.AccentColor;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                _pending.Accent = Look.Hex(d.Color);
                Changed();
            }
        }

        private void PickFont()
        {
            using (FontDialog d = new FontDialog())
            {
                d.FontMustExist = true;
                d.ShowEffects = false;
                d.AllowVerticalFonts = false;
                try { d.Font = Theme.MakeFont(_pending.Font, 10f, ""); } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                _pending.Font = d.Font.FontFamily.Name;
                Changed();
            }
        }

        public override void OnShown()
        {
            // the bloom picture is rendered on first use; make sure the preview has it
            if (!Artwork.Ready)
            {
                Artwork.Prepare();
                _preview.Invalidate();
            }
        }

        private void PlayIntro()
        {
            using (IntroForm f = new IntroForm())
                f.ShowDialog(Main);
        }

        // ---------------------------------------------------------------- layout

        protected override void DoLayout()
        {
            if (_apply == null || _toggles == null) return;
            int y = Top0;
            int pw = Math.Max(Theme.D(300), (int)(Width * 0.42));
            int lw = Width - pw - Gap;
            int bottomBar = Theme.D(46);

            _left.SetBounds(0, y, lw, Height - y);
            _preview.SetBounds(lw + Gap, y, pw, Math.Max(Theme.D(200), Height - y - bottomBar));
            _apply.Location = new Point(Width - _apply.Width, Height - _apply.Height);
            _reset.Location = new Point(_apply.Left - _reset.Width - Theme.D(8), Height - _reset.Height);

            // cards stacked in the scrolling left column
            int w = lw - (_left.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0) - Theme.D(4);
            int cy = _left.AutoScrollPosition.Y;
            int sx = Theme.D(16), top = Theme.D(46);

            // accent
            int x = sx;
            int swatchRows = 1;
            foreach (Swatch s in _swatches)
            {
                if (x + s.Width > w - Theme.D(16)) { x = sx; swatchRows++; }
                s.Location = new Point(x, top + (swatchRows - 1) * Theme.D(36));
                x += s.Width + Theme.D(6);
            }
            if (x + _custom.Width > w - Theme.D(16)) { x = sx; swatchRows++; }
            _custom.Location = new Point(x, top + (swatchRows - 1) * Theme.D(36));
            int ah = top + swatchRows * Theme.D(36) + Theme.D(26);
            _hex.Location = new Point(sx, ah - Theme.D(26));
            _accent.SetBounds(0, cy, w, ah);
            cy += ah + Gap;

            // font: picks (wrapping), "More fonts", then a sample line
            int fx = sx, fy = Theme.D(44);
            List<FlatButton> all = new List<FlatButton>(_fontButtons);
            all.Add(_moreFonts);
            foreach (FlatButton b in all)
            {
                if (fx + b.Width > w - Theme.D(16)) { fx = sx; fy += b.Height + Theme.D(6); }
                b.Location = new Point(fx, fy);
                fx += b.Width + Theme.D(6);
            }
            fy += _moreFonts.Height + Theme.D(10);
            int sampleH = TextRenderer.MeasureText("Ag", _sample.Font).Height + Theme.D(4);
            _sample.SetBounds(sx, fy, w - sx * 2, sampleH);
            int fh = fy + sampleH + Theme.D(12);
            _font.SetBounds(0, cy, w, fh);
            cy += fh + Gap;

            cy = PlaceChoices(_art, _artButtons, w, cy);

            cy = PlaceChoices(_bg, _bgButtons, w, cy);

            int th = Theme.D(46) + 2 * SwitchList.RowHeight;
            _style.SetBounds(0, cy, w, th);
            _toggles.SetBounds(Theme.D(6), Theme.D(40), w - Theme.D(12), th - Theme.D(44));
            cy += th + Gap;

            cy = PlaceChoices(_corners, _cornerButtons, w, cy);
            cy = PlaceChoices(_size, _sizeButtons, w, cy);

            int ih = Theme.D(90);
            _intro.SetBounds(0, cy, w, ih);
            _play.Location = new Point(sx, Theme.D(44));
            _playAtStart.Location = new Point(_play.Right + Theme.D(16), Theme.D(44) + (_play.Height - _playAtStart.PreferredSize.Height) / 2);
            cy += ih;

            _left.AutoScrollMinSize = new Size(0, cy - _left.AutoScrollPosition.Y);
        }

        /// <summary>Lays out a row of choice buttons, wrapping if the card is narrow.</summary>
        private static int PlaceChoices(Card card, List<FlatButton> buttons, int w, int cy)
        {
            int x = Theme.D(16), y = Theme.D(44);
            foreach (FlatButton b in buttons)
            {
                if (x + b.Width > w - Theme.D(16)) { x = Theme.D(16); y += b.Height + Theme.D(6); }
                b.Location = new Point(x, y);
                x += b.Width + Theme.D(6);
            }
            int h = y + buttons[0].Height + Theme.D(16);
            card.SetBounds(0, cy, w, h);
            return cy + h + Gap;
        }
    }
}
