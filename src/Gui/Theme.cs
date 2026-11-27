using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// Colours and fonts in one place. The palette is pulled from the intro
    /// animation: black background, deep rose to pale pink, a warm gold for the
    /// flower's centre used as the warning colour.
    /// </summary>
    internal static class Theme
    {
        // ------------------------------------------------------------ scaling
        //
        // The app is DPI aware, so fonts (in points) grow with Windows' display
        // scaling on their own. Every pixel measurement in the layout has to grow
        // with them, or at 150% the text no longer fits its boxes. D() does that.

        /// <summary>
        /// The user's own "interface size" on top of Windows scaling (Backup &amp;
        /// revert page). VEKZY_UI_ZOOM overrides it, handy for checking layouts.
        /// </summary>
        public static readonly float Zoom = ReadZoom();
        public static readonly float Scale = ReadScale() * Zoom;

        private static float ReadZoom()
        {
            string v = Environment.GetEnvironmentVariable("VEKZY_UI_ZOOM");
            if (string.IsNullOrEmpty(v)) v = State.Get("ui.zoom", "1");
            float z;
            if (!float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out z)) z = 1f;
            return Math.Max(0.8f, Math.Min(2f, z));
        }

        private static float ReadScale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    return Math.Max(1f, g.DpiX / 96f);
            }
            catch { return 1f; }
        }

        public static int D(int px)
        {
            return (int)Math.Round(px * Scale);
        }

        // ------------------------------------------------------------ colours
        //
        // All of these come from the Appearance page (see Look). They're read
        // once at start; changing them takes an app restart, which the
        // Appearance page does for you.

        public static readonly Look Current = Look.Load();
        private static readonly Colors C = Current.Compute();

        public static readonly Color Bg = C.Bg;
        public static readonly Color Sidebar = C.Sidebar;
        public static readonly Color Card = C.Card;
        public static readonly Color CardHover = C.CardHover;
        public static readonly Color Line = C.Line;

        public static readonly Color Text = Color.FromArgb(236, 232, 240);
        public static readonly Color TextDim = Color.FromArgb(150, 144, 160);
        public static readonly Color TextFaint = Color.FromArgb(95, 90, 105);

        public static readonly Color Accent = C.Accent;
        public static readonly Color AccentSoft = C.Soft;
        public static readonly Color AccentDeep = C.Deep;
        public static readonly Color CardSelected = C.Selected;
        public static readonly Color Gold = Color.FromArgb(255, 190, 80);
        public static readonly Color Good = Color.FromArgb(80, 220, 150);
        public static readonly Color Bad = Color.FromArgb(255, 85, 85);

        // The font family comes from the Appearance page. MakeFont copes with
        // families that have no Semibold or Light cut by falling back to Bold /
        // Regular, so any installed font works.
        public static readonly Font Title = MakeFont(Current.Font, 20f * Zoom, "Semibold");
        public static readonly Font Heading = MakeFont(Current.Font, 12f * Zoom, "Semibold");
        public static readonly Font Body = MakeFont(Current.Font, 9.5f * Zoom, "");
        public static readonly Font BodyBold = MakeFont(Current.Font, 9.75f * Zoom, "Semibold");
        public static readonly Font Small = MakeFont(Current.Font, 8.25f * Zoom, "");
        public static readonly Font Tiny = MakeFont(Current.Font, 7f * Zoom, "Semibold");
        public static readonly Font Mono = new Font("Consolas", 9f * Zoom, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Big = MakeFont(Current.Font, 22f * Zoom, "Light");

        public static bool FontInstalled(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            try
            {
                using (Font f = new Font(name, 10f))
                    return string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        /// <summary>family + weight ("", "Semibold", "Light"), with sensible fallbacks.</summary>
        public static Font MakeFont(string family, float size, string weight)
        {
            if (!FontInstalled(family)) family = "Segoe UI";
            if (weight.Length > 0 && FontInstalled(family + " " + weight))
                return new Font(family + " " + weight, size, FontStyle.Regular, GraphicsUnit.Point);
            FontStyle style = weight == "Semibold" ? FontStyle.Bold : FontStyle.Regular;
            try { return new Font(family, size, style, GraphicsUnit.Point); }
            catch { return new Font(family, size, FontStyle.Regular, GraphicsUnit.Point); }   // some fonts have no bold
        }

        // ------------------------------------------------------------ icons

        public static readonly Font IconFont = new Font(
            IsFontInstalled("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets", 11f * Zoom);
        public static readonly Font IconFontSmall = new Font(IconFont.FontFamily, 10f * Zoom);

        private static bool IsFontInstalled(string name)
        {
            using (Font f = new Font(name, 10f))
                return string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase);
        }

        // ------------------------------------------------------------ artwork

        /// <summary>
        /// The VekzyTweaks flower, painted in whatever colours you pass. Same shape
        /// as the app icon, so with a custom accent the logo still matches.
        /// alpha scales everything for faint background art.
        /// </summary>
        public static void DrawFlower(Graphics g, RectangleF r, Color accent, Color soft, Color deep, int alpha)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float S = Math.Min(r.Width, r.Height);
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            object[][] layers =
            {
                new object[] { 6, 0.40f, 0.17f, deep, 0.0 },
                new object[] { 6, 0.31f, 0.14f, accent, Math.PI / 6 },
                new object[] { 5, 0.21f, 0.11f, soft, 0.3 },
            };
            foreach (object[] layer in layers)
            {
                int n = (int)layer[0];
                float L = (float)layer[1], w = (float)layer[2];
                Color col = (Color)layer[3];
                double az = (double)layer[4];
                using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, col)))
                {
                    for (int k = 0; k < n; k++)
                    {
                        double a = az + 2 * Math.PI * k / n;
                        double ca = Math.Cos(a), sa = Math.Sin(a);
                        PointF[] pts = new PointF[42];
                        for (int i = 0; i <= 20; i++)
                        {
                            double t = i / 20.0;
                            double rr = L * S * t;
                            double h = w * S * Math.Pow(Math.Sin(Math.PI * t), 0.8);
                            pts[i] = new PointF((float)(cx + rr * ca - h * sa), (float)(cy + rr * sa + h * ca));
                            pts[41 - i] = new PointF((float)(cx + rr * ca + h * sa), (float)(cy + rr * sa - h * ca));
                        }
                        g.FillPolygon(b, pts);
                    }
                }
            }
            using (SolidBrush c = new SolidBrush(Color.FromArgb(alpha, Gold)))
                g.FillEllipse(c, cx - S * 0.09f, cy - S * 0.09f, S * 0.18f, S * 0.18f);
            using (SolidBrush c = new SolidBrush(Color.FromArgb(alpha, 255, 225, 140)))
                g.FillEllipse(c, cx - S * 0.06f, cy - S * 0.06f, S * 0.08f, S * 0.08f);
            g.SmoothingMode = old;
        }

        /// <summary>A soft coloured glow, used behind page titles.</summary>
        public static void Glow(Graphics g, RectangleF r, Color c, int alpha)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(r);
                using (PathGradientBrush b = new PathGradientBrush(p))
                {
                    b.CenterColor = Color.FromArgb(alpha, c);
                    b.SurroundColors = new Color[] { Color.FromArgb(0, c) };
                    g.FillPath(b, p);
                }
            }
        }

        /// <summary>The category's own colour when colourful categories are on, else the accent.</summary>
        public static Color CategoryColor(string cat)
        {
            return Current.ColorfulCategories ? Look.CategoryColor(cat) : AccentSoft;
        }

        /// <summary>An icon per category, so long lists are scannable at a glance.</summary>
        public static string CategoryGlyph(string cat)
        {
            switch (cat)
            {
                case "All": return "\uE71D";        // all apps
                case "New in Vekzy": return "\uE735"; // star
                case "Gaming": return "\uE7FC";     // controller
                case "Latency": return "\uE916";    // stopwatch
                case "Network": return "\uE701";    // wifi
                case "Power": return "\uE945";      // lightning
                case "Memory": return "\uE950";     // chip
                case "Services": return "\uE713";   // gear
                case "Privacy": return "\uE72E";    // lock
                case "Visual": return "\uE790";     // palette
                case "Explorer": return "\uE8B7";   // folder
                case "Taskbar": return "\uE7C4";    // task view
                case "Boot": return "\uE7E8";       // power button
                case "Storage": return "\uEDA2";    // drive
                case "Updates": return "\uE895";    // sync
                case "Extreme": return "\uE7BA";    // warning
                case "Debloat": return "\uE74D";    // bin
                default: return "\uE9E9";
            }
        }

        private static Image _logo;
        private static bool _logoTried;

        /// <summary>The flower logo baked into the exe by build.bat. Null if it's missing.</summary>
        public static Image Logo
        {
            get
            {
                if (_logoTried) return _logo;
                _logoTried = true;
                try
                {
                    System.IO.Stream s = typeof(Theme).Assembly.GetManifestResourceStream("VekzyTweaks.logo.png");
                    if (s != null) _logo = Image.FromStream(s);
                }
                catch { }
                return _logo;
            }
        }

        public static Icon AppIcon()
        {
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { return null; }
        }

        public static Color RiskColor(Risk r)
        {
            switch (r)
            {
                case Risk.Safe: return Good;
                case Risk.Moderate: return Gold;
                default: return Bad;
            }
        }

        public static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = Math.Min((int)(D(radius) * Current.RoundFactor) * 2, Math.Min(r.Width, r.Height));
            if (d <= 0)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRounded(Graphics g, Color c, Rectangle r, int radius)
        {
            using (GraphicsPath p = Rounded(r, radius))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        /// <summary>A small pill with text in it, returns its width.</summary>
        public static int Badge(Graphics g, string text, Color c, int x, int y)
        {
            Size s = TextRenderer.MeasureText(g, text, Tiny, Size.Empty, TextFormatFlags.NoPadding);
            Rectangle r = new Rectangle(x, y, s.Width + D(10), D(16));
            FillRounded(g, Color.FromArgb(40, c), r, 7);
            TextRenderer.DrawText(g, text, Tiny, r, c,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return r.Width;
        }

        // ------------------------------------------------------------ dark chrome

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        /// <summary>Dark title bar on Windows 10 2004+ and 11. Silently does nothing elsewhere.</summary>
        public static void DarkTitleBar(Form f)
        {
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(f.Handle, 20, ref on, 4) != 0)
                    DwmSetWindowAttribute(f.Handle, 19, ref on, 4);   // pre-20H1 used 19
            }
            catch { }
        }

        /// <summary>Dark scrollbars for anything that scrolls.</summary>
        public static void DarkScrollbars(Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
        }
    }
}
