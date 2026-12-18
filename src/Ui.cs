using System;
using System.Text;

namespace VekzyTweaks
{
    /// <summary>Console output. Everything is red, dim lines are dark red.</summary>
    internal static class Ui
    {
        private const ConsoleColor Main = ConsoleColor.Red;
        private const ConsoleColor Low = ConsoleColor.DarkRed;
        private const ConsoleColor High = ConsoleColor.White;

        private static readonly string[] Logo =
        {
            @"  ██╗   ██╗███████╗██╗  ██╗███████╗██╗   ██╗",
            @"  ██║   ██║██╔════╝██║ ██╔╝╚══███╔╝╚██╗ ██╔╝",
            @"  ██║   ██║█████╗  █████╔╝   ███╔╝  ╚████╔╝ ",
            @"  ╚██╗ ██╔╝██╔══╝  ██╔═██╗  ███╔╝    ╚██╔╝  ",
            @"   ╚████╔╝ ███████╗██║  ██╗███████╗   ██║   ",
            @"    ╚═══╝  ╚══════╝╚═╝  ╚═╝╚══════╝   ╚═╝   "
        };

        public static void Setup()
        {
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
            try { Console.Title = "VekzyTweaks " + Program.Version; } catch { }
            try
            {
                if (Console.WindowWidth < 100 && Console.LargestWindowWidth >= 100)
                    Console.SetWindowSize(100, Math.Min(36, Console.LargestWindowHeight));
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
                Console.ForegroundColor = i < 3 ? Main : Low;
                Console.WriteLine(Logo[i]);
            }
            Console.ForegroundColor = Low;
            Console.WriteLine("  tweaks " + Program.Version + "  -  Windows 10 / 11 optimizer");
            Console.WriteLine();
            Console.ForegroundColor = Main;
        }

        public static void Section(string title)
        {
            Console.WriteLine();
            Console.ForegroundColor = Main;
            Console.Write("  ── ");
            Console.ForegroundColor = High;
            Console.Write(title.ToUpperInvariant());
            Console.ForegroundColor = Main;
            int pad = Math.Max(3, 60 - title.Length);
            Console.WriteLine(" " + new string('─', pad));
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
}
