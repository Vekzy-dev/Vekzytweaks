using System;
using System.Drawing;
using System.Globalization;

namespace VekzyTweaks.Gui
{
    /// <summary>The full set of colours the app paints with.</summary>
    internal sealed class Colors
    {
        public Color Bg, Sidebar, Card, CardHover, Line;
        public Color Accent, Soft, Deep, Selected;
    }

    /// <summary>
    /// Everything on the Appearance page. Saved in state.db, read once at start
    /// (WinForms has no cheap way to repaint every colour live), and also used by
    /// the preview so what you see there is exactly what you get after restart.
    /// </summary>
    internal sealed class Look
    {
        public string Accent = "Rose";       // a preset name, or "#RRGGBB"
        public string Background = "Midnight";
        public bool ColorfulCategories = true;
        public bool Glow = true;
        public int Roundness = 1;            // 0 sharp, 1 rounded, 2 extra round
        public string Zoom = "1";
        public string Font = "Segoe UI";
        public string Artwork = "Bloom";      // Bloom (ASCII flower from the intro), Flower, None

        public static readonly string[] Artworks = { "Bloom", "Flower", "None" };

        /// <summary>Fonts offered as quick picks, when they're installed. Any other font works via "More fonts".</summary>
        public static readonly string[] FontPicks =
        {
            "Segoe UI", "Segoe UI Variable Display", "Bahnschrift", "Cascadia Code", "Consolas",
            "Calibri", "Trebuchet MS", "Verdana", "Arial", "Georgia"
        };

        public static readonly string[] Backgrounds = { "Midnight", "OLED black", "Slate", "Tinted" };

        public static Look Load()
        {
            Look l = new Look();
            l.Accent = State.Get("ui.accent", "Rose");
            l.Background = State.Get("ui.bg", "Midnight");
            l.ColorfulCategories = State.GetBool("ui.catcolors", true);
            l.Glow = State.GetBool("ui.glow", true);
            int r;
            l.Roundness = int.TryParse(State.Get("ui.round", "1"), out r) ? Math.Max(0, Math.Min(2, r)) : 1;
            l.Zoom = State.Get("ui.zoom", "1");
            l.Font = State.Get("ui.font", "Segoe UI");
            l.Artwork = State.Get("ui.art", "Bloom");
            string ef = Environment.GetEnvironmentVariable("VEKZY_FONT");
            if (!string.IsNullOrEmpty(ef)) l.Font = ef;

            string env = Environment.GetEnvironmentVariable("VEKZY_ACCENT");
            if (!string.IsNullOrEmpty(env)) l.Accent = env;
            env = Environment.GetEnvironmentVariable("VEKZY_BG");
            if (!string.IsNullOrEmpty(env)) l.Background = env;
            return l;
        }

        public void Save()
        {
            State.Set("ui.accent", Accent);
            State.Set("ui.bg", Background);
            State.SetBool("ui.catcolors", ColorfulCategories);
            State.SetBool("ui.glow", Glow);
            State.Set("ui.round", Roundness.ToString(CultureInfo.InvariantCulture));
            State.Set("ui.zoom", Zoom);
            State.Set("ui.font", Font);
            State.Set("ui.art", Artwork);
            State.Save();
        }

        public Look Copy()
        {
            return (Look)MemberwiseClone();
        }

        public bool SameAs(Look o)
        {
            return Accent == o.Accent && Background == o.Background && ColorfulCategories == o.ColorfulCategories &&
                   Glow == o.Glow && Roundness == o.Roundness && Zoom == o.Zoom && Font == o.Font && Artwork == o.Artwork;
        }

        public float RoundFactor
        {
            get { return Roundness == 0 ? 0.35f : Roundness == 2 ? 1.7f : 1f; }
        }

        // ------------------------------------------------------------ colours

        public static readonly string[] PresetNames = { "Rose", "Violet", "Ocean", "Mint", "Amber", "Crimson", "Sky", "Lime" };
        private static readonly Color[] PresetColors =
        {
            Color.FromArgb(255, 46, 108),   // rose, matches the intro flower
            Color.FromArgb(150, 92, 255),   // violet
            Color.FromArgb(32, 168, 255),   // ocean
            Color.FromArgb(36, 214, 150),   // mint
            Color.FromArgb(255, 148, 36),   // amber
            Color.FromArgb(235, 40, 50),    // crimson
            Color.FromArgb(90, 200, 250),   // sky
            Color.FromArgb(150, 220, 40),   // lime
        };

        public static Color PresetColor(string name)
        {
            for (int i = 0; i < PresetNames.Length; i++)
                if (string.Equals(PresetNames[i], name, StringComparison.OrdinalIgnoreCase)) return PresetColors[i];
            return PresetColors[0];
        }

        public Color AccentColor
        {
            get
            {
                if (Accent != null && Accent.StartsWith("#") && Accent.Length == 7)
                {
                    int rgb;
                    if (int.TryParse(Accent.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
                        return Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
                }
                return PresetColor(Accent);
            }
        }

        public static string Hex(Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        public static Color Mix(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        /// <summary>
        /// Builds the whole palette. Any accent works: the soft and deep shades are
        /// mixed from it, so a custom colour looks as considered as the presets.
        /// </summary>
        public Colors Compute()
        {
            Colors c = new Colors();
            Color a = AccentColor;

            // very dark accents vanish on a dark UI, so lift them a little
            double lum = (0.299 * a.R + 0.587 * a.G + 0.114 * a.B) / 255;
            if (lum < 0.35) a = Mix(a, Color.White, 0.35 - lum);

            c.Accent = a;
            c.Soft = Mix(a, Color.White, 0.42);
            c.Deep = Mix(a, Color.Black, 0.42);

            switch (Background)
            {
                case "OLED black":
                    c.Bg = Color.FromArgb(0, 0, 0);
                    c.Sidebar = Color.FromArgb(7, 7, 9);
                    c.Card = Color.FromArgb(15, 15, 18);
                    c.CardHover = Color.FromArgb(24, 24, 28);
                    c.Line = Color.FromArgb(34, 34, 40);
                    break;
                case "Slate":
                    c.Bg = Color.FromArgb(14, 17, 23);
                    c.Sidebar = Color.FromArgb(19, 23, 30);
                    c.Card = Color.FromArgb(26, 31, 40);
                    c.CardHover = Color.FromArgb(34, 40, 51);
                    c.Line = Color.FromArgb(44, 51, 63);
                    break;
                case "Tinted":
                    // the background takes on a hint of the accent
                    Color baseDark = Color.FromArgb(10, 9, 12);
                    c.Bg = Mix(baseDark, a, 0.04);
                    c.Sidebar = Mix(Color.FromArgb(15, 14, 18), a, 0.07);
                    c.Card = Mix(Color.FromArgb(21, 20, 26), a, 0.08);
                    c.CardHover = Mix(Color.FromArgb(29, 27, 35), a, 0.10);
                    c.Line = Mix(Color.FromArgb(38, 35, 45), a, 0.12);
                    break;
                default: // Midnight
                    c.Bg = Color.FromArgb(10, 9, 12);
                    c.Sidebar = Color.FromArgb(16, 14, 19);
                    c.Card = Color.FromArgb(22, 20, 27);
                    c.CardHover = Color.FromArgb(30, 27, 36);
                    c.Line = Color.FromArgb(38, 35, 45);
                    break;
            }
            c.Selected = Mix(c.Card, a, 0.20);
            return c;
        }

        // ------------------------------------------------------------ categories

        /// <summary>Own colour per category, used when "colourful categories" is on.</summary>
        public static Color CategoryColor(string cat)
        {
            switch (cat)
            {
                case "Gaming": return Color.FromArgb(255, 92, 128);
                case "Latency": return Color.FromArgb(255, 160, 64);
                case "Network": return Color.FromArgb(56, 189, 248);
                case "Power": return Color.FromArgb(250, 204, 21);
                case "Memory": return Color.FromArgb(167, 139, 250);
                case "Services": return Color.FromArgb(129, 140, 248);
                case "Privacy": return Color.FromArgb(52, 211, 153);
                case "Visual": return Color.FromArgb(244, 114, 182);
                case "Explorer": return Color.FromArgb(251, 191, 36);
                case "Taskbar": return Color.FromArgb(217, 112, 255);
                case "Boot": return Color.FromArgb(45, 212, 191);
                case "Storage": return Color.FromArgb(96, 165, 250);
                case "Updates": return Color.FromArgb(163, 230, 53);
                case "Extreme": return Color.FromArgb(248, 113, 113);
                case "Debloat": return Color.FromArgb(251, 146, 60);
                case "New in Vekzy": return Color.FromArgb(255, 190, 80);
                default: return Color.FromArgb(200, 196, 210);
            }
        }
    }
}
