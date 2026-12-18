using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace VekzyTweaks
{
    /// <summary>Console output. Everything is red, dim lines are dark red.</summary>
    internal static class Ui
    {
        private const ConsoleColor Main = ConsoleColor.Red;
        private const ConsoleColor Low = ConsoleColor.DarkRed;
        private const ConsoleColor High = ConsoleColor.White;

        // "Bloody" figlet font
        private static readonly string[] Logo =
        {
            @"   ██▒   █▓▓█████  ██ ▄█▀▒███████▒▓██   ██▓",
            @"  ▓██░   █▒▓█   ▀  ██▄█▒ ▒ ▒ ▒ ▄▀░ ▒██  ██▒",
            @"   ▓██  █▒░▒███   ▓███▄░ ░ ▒ ▄▀▒░   ▒██ ██░",
            @"    ▒██ █░░▒▓█  ▄ ▓██ █▄   ▄▀▒   ░  ░ ▐██▓░",
            @"     ▒▀█░  ░▒████▒▒██▒ █▄▒███████▒  ░ ██▒▓░",
            @"     ░ ▐░  ░░ ▒░ ░▒ ▒▒ ▓▒░▒▒ ▓░▒░▒   ██▒▒▒",
            @"     ░ ░░   ░ ░  ░░ ░▒ ▒░░░▒ ▒ ░ ▒ ▓██ ░▒░",
            @"       ░░     ░   ░ ░░ ░ ░ ░ ░ ░ ░ ▒ ▒ ░░",
            @"        ░     ░  ░░  ░     ░ ░     ░ ░",
            @"       ░                 ░         ░ ░"
        };

        public static void Setup()
        {
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
            try { Console.Title = "VekzyTweaks " + Program.Version; } catch { }
            ConsoleFont.EnsureUnicode();
            try
            {
                if (Console.BufferWidth < 110) Console.BufferWidth = 110;
                if (Console.WindowWidth < 104 && Console.LargestWindowWidth >= 104)
                    Console.SetWindowSize(104, Math.Min(40, Console.LargestWindowHeight));
                if (Console.BufferHeight < 3000) Console.BufferHeight = 3000;
            }
            catch { }
            try { Console.BackgroundColor = ConsoleColor.Black; Console.Clear(); } catch { }
            Console.ForegroundColor = Main;
        }

        public static void Banner()
        {
            Console.WriteLine();
            for (int i = 0; i < Logo.Length; i++)
            {
                Console.ForegroundColor = i < 5 ? Main : Low;
                Console.WriteLine(Logo[i]);
            }
            Pixel.Write("TWEAKS " + Program.Version, Low, 2);
            Console.ForegroundColor = Low;
            Console.WriteLine("  Windows 10 / 11 optimizer  -  " + Os.Name);
            Console.WriteLine();
            Console.ForegroundColor = Main;
        }

        public static void Section(string title)
        {
            Console.WriteLine();
            if (!Pixel.Write(title, Main, 2))
            {
                Console.ForegroundColor = High;
                Console.WriteLine("  " + title.ToUpperInvariant());
            }
            Console.ForegroundColor = Low;
            Console.WriteLine("  " + new string('─', 64));
            Console.ForegroundColor = Main;
        }

        public static void Step(string text) { Mark("..", Low, text, Main); }
        public static void Ok(string text) { Mark("+", Main, text, Main); }
        public static void Warn(string text) { Mark("!", High, text, Main); }
        public static void Fail(string text) { Mark("x", High, text, Low); }
        public static void Bad(string text) { Mark("x", High, text, Main); }

        public static void Line(string text)
        {
            Console.ForegroundColor = Main;
            Console.WriteLine("  " + text);
        }

        public static void Dim(string text)
        {
            Console.ForegroundColor = Low;
            Console.WriteLine("  " + text);
            Console.ForegroundColor = Main;
        }

        public static void Blank() { Console.WriteLine(); }

        private static void Mark(string mark, ConsoleColor markColor, string text, ConsoleColor textColor)
        {
            Console.ForegroundColor = Low;
            Console.Write("  [");
            Console.ForegroundColor = markColor;
            Console.Write(mark);
            Console.ForegroundColor = Low;
            Console.Write("] ");
            Console.ForegroundColor = textColor;
            Console.WriteLine(text);
            Console.ForegroundColor = Main;
        }

        public static bool YesNo(string question, bool yes, bool auto)
        {
            Console.ForegroundColor = High;
            Console.Write("  ? ");
            Console.ForegroundColor = Main;
            Console.Write(question + " ");
            Console.ForegroundColor = Low;
            Console.Write(yes ? "[Y/n] " : "[y/N] ");
            Console.ForegroundColor = High;
            if (auto) { Console.WriteLine(yes ? "y" : "n"); Console.ForegroundColor = Main; return yes; }

            while (true)
            {
                string a = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
                Console.ForegroundColor = Main;
                if (a.Length == 0) return yes;
                if (a == "y" || a == "yes" || a == "j" || a == "ja") return true;
                if (a == "n" || a == "no" || a == "nein") return false;
                Console.ForegroundColor = Low;
                Console.Write("    y or n: ");
                Console.ForegroundColor = High;
            }
        }

        public static int Choice(string question, string[] options, int def, bool auto)
        {
            Console.ForegroundColor = High;
            Console.Write("  ? ");
            Console.ForegroundColor = Main;
            Console.WriteLine(question);
            for (int i = 0; i < options.Length; i++)
            {
                Console.ForegroundColor = i == def ? Main : Low;
                Console.WriteLine("      " + (i + 1) + "  " + options[i]);
            }
            Console.ForegroundColor = Low;
            Console.Write("    choose 1-" + options.Length + " [" + (def + 1) + "]: ");
            Console.ForegroundColor = High;
            if (auto) { Console.WriteLine(def + 1); Console.ForegroundColor = Main; return def; }

            while (true)
            {
                string a = (Console.ReadLine() ?? "").Trim();
                Console.ForegroundColor = Main;
                if (a.Length == 0) return def;
                int n;
                if (int.TryParse(a, out n) && n >= 1 && n <= options.Length) return n - 1;
                Console.ForegroundColor = Low;
                Console.Write("    choose 1-" + options.Length + ": ");
                Console.ForegroundColor = High;
            }
        }

        public static void Pause()
        {
            Console.WriteLine();
            Console.ForegroundColor = Low;
            Console.Write("  press any key to close");
            try { Console.ReadKey(true); } catch { Console.ReadLine(); }
            Console.ResetColor();
            Console.WriteLine();
        }
    }

    /// <summary>
    /// Small blocky pixel font (5 px tall, Minecraft style) drawn with half
    /// blocks, so each letter is 3 lines tall. Used for section titles.
    /// </summary>
    internal static class Pixel
    {
        private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            { ' ', new string[] { "00", "00", "00", "00", "00" } },
            { '!', new string[] { "1", "1", "1", "0", "1" } },
            { '-', new string[] { "000", "000", "111", "000", "000" } },
            { '.', new string[] { "0", "0", "0", "0", "1" } },
            { '0', new string[] { "01110", "10011", "10101", "11001", "01110" } },
            { '1', new string[] { "010", "110", "010", "010", "111" } },
            { '2', new string[] { "11110", "00001", "01110", "10000", "11111" } },
            { '3', new string[] { "11110", "00001", "01110", "00001", "11110" } },
            { '4', new string[] { "10010", "10010", "11111", "00010", "00010" } },
            { '5', new string[] { "11111", "10000", "11110", "00001", "11110" } },
            { '6', new string[] { "01110", "10000", "11110", "10001", "01110" } },
            { '7', new string[] { "11111", "00001", "00010", "00100", "00100" } },
            { '8', new string[] { "01110", "10001", "01110", "10001", "01110" } },
            { '9', new string[] { "01110", "10001", "01111", "00001", "01110" } },
            { 'A', new string[] { "01110", "10001", "11111", "10001", "10001" } },
            { 'B', new string[] { "11110", "10001", "11110", "10001", "11110" } },
            { 'C', new string[] { "01111", "10000", "10000", "10000", "01111" } },
            { 'D', new string[] { "11110", "10001", "10001", "10001", "11110" } },
            { 'E', new string[] { "11111", "10000", "11110", "10000", "11111" } },
            { 'F', new string[] { "11111", "10000", "11110", "10000", "10000" } },
            { 'G', new string[] { "01111", "10000", "10011", "10001", "01111" } },
            { 'H', new string[] { "10001", "10001", "11111", "10001", "10001" } },
            { 'I', new string[] { "111", "010", "010", "010", "111" } },
            { 'J', new string[] { "00001", "00001", "00001", "10001", "01110" } },
            { 'K', new string[] { "10001", "10010", "11100", "10010", "10001" } },
            { 'L', new string[] { "10000", "10000", "10000", "10000", "11111" } },
            { 'M', new string[] { "10001", "11011", "10101", "10001", "10001" } },
            { 'N', new string[] { "10001", "11001", "10101", "10011", "10001" } },
            { 'O', new string[] { "01110", "10001", "10001", "10001", "01110" } },
            { 'P', new string[] { "11110", "10001", "11110", "10000", "10000" } },
            { 'Q', new string[] { "01110", "10001", "10001", "10010", "01101" } },
            { 'R', new string[] { "11110", "10001", "11110", "10010", "10001" } },
            { 'S', new string[] { "01111", "10000", "01110", "00001", "11110" } },
            { 'T', new string[] { "11111", "00100", "00100", "00100", "00100" } },
            { 'U', new string[] { "10001", "10001", "10001", "10001", "01110" } },
            { 'V', new string[] { "10001", "10001", "10001", "01010", "00100" } },
            { 'W', new string[] { "10001", "10001", "10101", "11011", "10001" } },
            { 'X', new string[] { "10001", "01010", "00100", "01010", "10001" } },
            { 'Y', new string[] { "10001", "01010", "00100", "00100", "00100" } },
            { 'Z', new string[] { "11111", "00010", "00100", "01000", "11111" } },
        };

        /// <summary>False when the text has a character the font lacks or won't fit.</summary>
        public static bool Write(string text, ConsoleColor color, int indent)
        {
            text = text.ToUpperInvariant();
            List<string[]> chars = new List<string[]>();
            int width = indent;
            foreach (char c in text)
            {
                string[] g;
                if (!Glyphs.TryGetValue(c, out g)) return false;
                chars.Add(g);
                width += g[0].Length + 1;
            }
            int max = 100;
            try { if (Console.BufferWidth > 40) max = Console.BufferWidth - 1; } catch { }
            if (width > max) return false;

            StringBuilder[] rows = { new StringBuilder(), new StringBuilder(), new StringBuilder() };
            foreach (StringBuilder r in rows) r.Append(' ', indent);
            foreach (string[] g in chars)
            {
                for (int x = 0; x < g[0].Length; x++)
                {
                    for (int r = 0; r < 3; r++)
                    {
                        bool top = g[r * 2][x] == '1';
                        bool bottom = r * 2 + 1 < g.Length && g[r * 2 + 1][x] == '1';
                        rows[r].Append(top && bottom ? '█' : top ? '▀' : bottom ? '▄' : ' ');
                    }
                }
                foreach (StringBuilder r in rows) r.Append(' ');
            }
            Console.ForegroundColor = color;
            foreach (StringBuilder r in rows) Console.WriteLine(r.ToString().TrimEnd());
            return true;
        }
    }

    internal static class Os
    {
        public static int Build { get { return Environment.OSVersion.Version.Build; } }
        public static bool Is11 { get { return Build >= 22000; } }
        public static string Name { get { return (Is11 ? "Windows 11" : "Windows 10") + " build " + Build; } }
    }

    /// <summary>
    /// Old Windows 10 consoles can still be on the raster "Terminal" font,
    /// which can't draw the logo or the pixel titles. Switch those to Consolas.
    /// Windows Terminal ignores this and already uses a font that works.
    /// </summary>
    internal static class ConsoleFont
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FontInfoEx
        {
            public int Size;
            public int Index;
            public short Width;
            public short Height;
            public int Family;
            public int Weight;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string Face;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int handle);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool GetCurrentConsoleFontEx(IntPtr output, bool max, ref FontInfoEx info);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetCurrentConsoleFontEx(IntPtr output, bool max, ref FontInfoEx info);

        public static void EnsureUnicode()
        {
            try
            {
                IntPtr h = GetStdHandle(-11);
                FontInfoEx f = new FontInfoEx();
                f.Size = Marshal.SizeOf(typeof(FontInfoEx));
                if (!GetCurrentConsoleFontEx(h, false, ref f)) return;
                bool raster = (f.Family & 0x04) == 0;   // TMPF_TRUETYPE not set
                if (!raster && f.Face != "Terminal") return;
                FontInfoEx n = new FontInfoEx();
                n.Size = f.Size;
                n.Height = 16;
                n.Family = 54;      // FF_MODERN | FIXED_PITCH | TRUETYPE
                n.Weight = 400;
                n.Face = "Consolas";
                SetCurrentConsoleFontEx(h, false, ref n);
            }
            catch { }
        }
    }
}
