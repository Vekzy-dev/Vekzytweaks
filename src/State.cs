using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VekzyTweaks
{
    /// <summary>
    /// Flat key/value store on disk. Holds applied flags, registry snapshots taken
    /// before each tweak, and bookkeeping like the original power scheme GUID.
    /// </summary>
    public static class State
    {
        private static Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded;
        private static readonly object Gate = new object();

        private static string FilePath
        {
            get { return Path.Combine(Logger.Dir, "state.db"); }
        }

        public static void Load()
        {
            lock (Gate)
            {
                if (_loaded) return;
                _loaded = true;
                try
                {
                    string path = FilePath;
                    // If the main file is missing or empty but the backup isn't, an
                    // earlier save was interrupted. The backup is one save behind,
                    // which beats losing every saved value.
                    bool mainOk = File.Exists(path) && new FileInfo(path).Length > 0;
                    if (!mainOk && File.Exists(path + ".bak"))
                    {
                        Logger.Warn("state.db missing or empty, loading state.db.bak");
                        path = path + ".bak";
                    }
                    if (!File.Exists(path)) return;
                    foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line[0] == '#') continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq);
                        string v = line.Substring(eq + 1);
                        _map[k] = Unb64(v);
                    }
                }
                catch (Exception ex) { Logger.Warn("state load: " + ex.Message); }
            }
        }

        public static void Save()
        {
            if (ReadOnly) return;
            lock (Gate)
            {
                try
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("# VekzyTweaks state - do not hand-edit while the app is running");
                    foreach (KeyValuePair<string, string> kv in _map)
                        sb.AppendLine(kv.Key + "=" + B64(kv.Value));

                    // Write a temp file and swap it in. Writing state.db in place
                    // means a crash or power cut mid-write leaves a half file, and
                    // this file is the only record of the values revert puts back.
                    string tmp = FilePath + ".tmp";
                    File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
                    if (File.Exists(FilePath)) File.Replace(tmp, FilePath, FilePath + ".bak", true);
                    else File.Move(tmp, FilePath);
                }
                catch (Exception ex) { Logger.Warn("state save: " + ex.Message); }
            }
        }

        /// <summary>Set for screenshot/test runs so they can never overwrite the real state.</summary>
        public static bool ReadOnly;

        public static string Get(string key, string def)
        {
            Load();
            lock (Gate)
            {
                string v;
                return _map.TryGetValue(key, out v) ? v : def;
            }
        }

        public static bool GetBool(string key, bool def)
        {
            return Get(key, def ? "1" : "0") == "1";
        }

        public static void Set(string key, string value)
        {
            Load();
            lock (Gate) { _map[key] = value ?? ""; }
        }

        public static void SetBool(string key, bool value)
        {
            Set(key, value ? "1" : "0");
        }

        public static void Remove(string key)
        {
            Load();
            lock (Gate) { _map.Remove(key); }
        }

        private static string B64(string s)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? ""));
        }

        private static string Unb64(string s)
        {
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
            catch { return s; }
        }
    }
}
