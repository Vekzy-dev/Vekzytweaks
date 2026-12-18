using System;
using System.Globalization;
using System.Text;
using Microsoft.Win32;

namespace VekzyTweaks
{
    /// <summary>
    /// Registry access with snapshot/restore so every tweak is reversible byte-for-byte.
    /// Snapshot strings are self-describing: "MISSING", "DWORD|1", "SZ|text", "BINARY|0a0b".
    /// </summary>
    public static class Reg
    {
        public static RegistryKey Root(string hive)
        {
            switch (hive)
            {
                case "HKLM": return Registry.LocalMachine;
                case "HKCU": return Registry.CurrentUser;
                case "HKCR": return Registry.ClassesRoot;
                case "HKU": return Registry.Users;
                default: throw new ArgumentException("Unknown hive: " + hive);
            }
        }

        public static int GetDword(string hive, string path, string name, int def)
        {
            using (RegistryKey k = Root(hive).OpenSubKey(path, false))
            {
                if (k == null) return def;
                object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v == null) return def;
                // unchecked: 0xFFFFFFFF is a legal DWORD and Convert.ToInt32 overflows on it
                try { return unchecked((int)Convert.ToInt64(v, CultureInfo.InvariantCulture)); }
                catch { return def; }
            }
        }

        public static string GetString(string hive, string path, string name, string def)
        {
            using (RegistryKey k = Root(hive).OpenSubKey(path, false))
            {
                if (k == null) return def;
                object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v == null) return def;
                string s = v as string;
                return s == null ? def : s;
            }
        }

        public static bool ValueExists(string hive, string path, string name)
        {
            using (RegistryKey k = Root(hive).OpenSubKey(path, false))
            {
                if (k == null) return false;
                foreach (string n in k.GetValueNames())
                    if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            }
        }

        public static void SetDword(string hive, string path, string name, int value)
        {
            using (RegistryKey k = Root(hive).CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree))
                k.SetValue(name, value, RegistryValueKind.DWord);
        }

        public static void SetString(string hive, string path, string name, string value)
        {
            using (RegistryKey k = Root(hive).CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree))
                k.SetValue(name, value, RegistryValueKind.String);
        }

        public static void SetBinary(string hive, string path, string name, byte[] value)
        {
            using (RegistryKey k = Root(hive).CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree))
                k.SetValue(name, value, RegistryValueKind.Binary);
        }

        public static void DeleteValue(string hive, string path, string name)
        {
            using (RegistryKey k = Root(hive).OpenSubKey(path, true))
            {
                if (k == null) return;
                try { k.DeleteValue(name, false); } catch { }
            }
        }

        /// <summary>Every value name and its string form under one key. Empty when the key is absent.</summary>
        public static System.Collections.Generic.Dictionary<string, string> GetValues(string hive, string path)
        {
            System.Collections.Generic.Dictionary<string, string> map =
                new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (RegistryKey k = Root(hive).OpenSubKey(path, false))
            {
                if (k == null) return map;
                foreach (string n in k.GetValueNames())
                {
                    object v = k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    map[n] = v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
                }
            }
            return map;
        }

        // ---------------------------------------------------------------- snapshot
        public static string Snapshot(string hive, string path, string name)
        {
            using (RegistryKey k = Root(hive).OpenSubKey(path, false))
            {
                if (k == null) return "MISSING";
                object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v == null) return "MISSING";

                RegistryValueKind kind = RegistryValueKind.Unknown;
                try { kind = k.GetValueKind(name); } catch { }

                byte[] bytes = v as byte[];
                if (bytes != null) return "BINARY|" + Hex(bytes);

                string[] multi = v as string[];
                if (multi != null)
                {
                    StringBuilder sb = new StringBuilder("MULTI|");
                    for (int i = 0; i < multi.Length; i++)
                    {
                        if (i > 0) sb.Append('\u0001');
                        sb.Append(multi[i]);
                    }
                    return sb.ToString();
                }

                if (kind == RegistryValueKind.ExpandString) return "EXPAND|" + Convert.ToString(v, CultureInfo.InvariantCulture);
                if (kind == RegistryValueKind.String) return "SZ|" + Convert.ToString(v, CultureInfo.InvariantCulture);

                // DWORD / QWORD / unknown numeric
                try
                {
                    long n = Convert.ToInt64(v, CultureInfo.InvariantCulture);
                    return "DWORD|" + n.ToString(CultureInfo.InvariantCulture);
                }
                catch { }

                return "SZ|" + Convert.ToString(v, CultureInfo.InvariantCulture);
            }
        }

        public static void Restore(string hive, string path, string name, string snapshot)
        {
            if (string.IsNullOrEmpty(snapshot) || snapshot == "MISSING")
            {
                DeleteValue(hive, path, name);
                return;
            }

            int bar = snapshot.IndexOf('|');
            if (bar < 0) return;
            string kind = snapshot.Substring(0, bar);
            string payload = snapshot.Substring(bar + 1);

            switch (kind)
            {
                case "DWORD":
                    // Snapshots of QWORD values land here too. Put those back as a
                    // QWORD instead of letting int.Parse blow up halfway through a revert.
                    long n = long.Parse(payload, CultureInfo.InvariantCulture);
                    if (n >= int.MinValue && n <= int.MaxValue)
                        SetDword(hive, path, name, (int)n);
                    else if (n > int.MaxValue && n <= uint.MaxValue)
                        SetDword(hive, path, name, unchecked((int)(uint)n));
                    else
                        using (RegistryKey q = Root(hive).CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree))
                            q.SetValue(name, n, RegistryValueKind.QWord);
                    break;
                case "SZ":
                    SetString(hive, path, name, payload);
                    break;
                case "EXPAND":
                    using (RegistryKey k = Root(hive).CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree))
                        k.SetValue(name, payload, RegistryValueKind.ExpandString);
                    break;
                case "BINARY":
                    SetBinary(hive, path, name, Unhex(payload));
                    break;
                case "MULTI":
                    using (RegistryKey k = Root(hive).CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree))
                        k.SetValue(name, payload.Split('\u0001'), RegistryValueKind.MultiString);
                    break;
            }
        }

        // ---------------------------------------------------------------- hex

        public static string Hex(byte[] data)
        {
            StringBuilder sb = new StringBuilder(data.Length * 2);
            for (int i = 0; i < data.Length; i++) sb.Append(data[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static byte[] Unhex(string hex)
        {
            if (hex.Length % 2 != 0) hex = "0" + hex;
            byte[] outBytes = new byte[hex.Length / 2];
            for (int i = 0; i < outBytes.Length; i++)
                outBytes[i] = byte.Parse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return outBytes;
        }
    }
}
