using System;
using System.IO;
using System.Text;

namespace VekzyTweaks
{
    public static class Logger
    {
        private static readonly object Gate = new object();
        private static string _dir;
        private static string _file;

        public static string Dir
        {
            get
            {
                if (_dir == null)
                {
                    string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                    _dir = Path.Combine(programData, "VekzyTweaks");
                    try { Directory.CreateDirectory(_dir); } catch { }
                }
                return _dir;
            }
        }

        private static string FilePath
        {
            get
            {
                if (_file == null)
                    _file = Path.Combine(Dir, "vekzy-" + DateTime.Now.ToString("yyyyMMdd") + ".log");
                return _file;
            }
        }

        public static void Line(string text)
        {
            lock (Gate)
            {
                try
                {
                    File.AppendAllText(FilePath,
                        DateTime.Now.ToString("HH:mm:ss") + "  " + text + Environment.NewLine,
                        Encoding.UTF8);
                }
                catch { }
            }
        }

        public static void Section(string title)
        {
            Line("");
            Line("===== " + title + " =====");
        }

        public static void Ok(string text)
        {
            Line("OK    " + text);
        }

        public static void Warn(string text)
        {
            Line("WARN  " + text);
        }

        public static void Fail(string text)
        {
            Line("FAIL  " + text);
        }
    }
}
