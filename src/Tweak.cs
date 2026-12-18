using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace VekzyTweaks
{
    public enum Risk
    {
        Safe,       // you won't notice anything except the speed
        Moderate,   // one feature stops working, everything else is fine
        Aggressive  // a real trade - read the "breaks" line before turning it on
    }

    public enum OpKind
    {
        Dword,
        String,
        ExpandString,
        Binary,
        MultiString,
        Delete
    }

    /// <summary>
    /// One registry write. A tweak is mostly a list of these, and because each one
    /// knows exactly which value it touches, the engine can snapshot it first and
    /// put it back later.
    /// </summary>
    public sealed class RegOp
    {
        public string Hive;
        public string Path;
        public string Name;
        public OpKind Kind;
        public int Dword;
        public string Text;
        public byte[] Bytes;

        private static RegOp New(string hive, string path, string name, OpKind kind)
        {
            RegOp o = new RegOp();
            o.Hive = hive;
            o.Path = path;
            o.Name = name;
            o.Kind = kind;
            return o;
        }

        public static RegOp D(string hive, string path, string name, int value)
        {
            RegOp o = New(hive, path, name, OpKind.Dword);
            o.Dword = value;
            return o;
        }

        public static RegOp S(string hive, string path, string name, string value)
        {
            RegOp o = New(hive, path, name, OpKind.String);
            o.Text = value;
            return o;
        }

        public static RegOp X(string hive, string path, string name, string value)
        {
            RegOp o = New(hive, path, name, OpKind.ExpandString);
            o.Text = value;
            return o;
        }

        public static RegOp B(string hive, string path, string name, byte[] value)
        {
            RegOp o = New(hive, path, name, OpKind.Binary);
            o.Bytes = value;
            return o;
        }

        public static RegOp Del(string hive, string path, string name)
        {
            return New(hive, path, name, OpKind.Delete);
        }

        // REG_MULTI_SZ. The parts are glued together with U+0001 because that
        // character can't show up in a real registry string.
        public static RegOp M(string hive, string path, string name, params string[] values)
        {
            RegOp o = New(hive, path, name, OpKind.MultiString);
            o.Text = string.Join("\u0001", values);
            return o;
        }

        public void Write()
        {
            switch (Kind)
            {
                case OpKind.Dword:
                    Reg.SetDword(Hive, Path, Name, Dword);
                    break;
                case OpKind.String:
                    Reg.SetString(Hive, Path, Name, Text);
                    break;
                case OpKind.ExpandString:
                    // This used to always write to HKCU, whatever the hive said.
                    using (RegistryKey k = Reg.Root(Hive).CreateSubKey(Path, RegistryKeyPermissionCheck.ReadWriteSubTree))
                        k.SetValue(Name, Text, RegistryValueKind.ExpandString);
                    break;
                case OpKind.Binary:
                    Reg.SetBinary(Hive, Path, Name, Bytes);
                    break;
                case OpKind.MultiString:
                    using (RegistryKey k = Reg.Root(Hive).CreateSubKey(Path, RegistryKeyPermissionCheck.ReadWriteSubTree))
                        k.SetValue(Name, Text.Split('\u0001'), RegistryValueKind.MultiString);
                    break;
                case OpKind.Delete:
                    Reg.DeleteValue(Hive, Path, Name);
                    break;
            }
        }

        /// <summary>Is the live value already what this op would write?</summary>
        public bool Matches()
        {
            switch (Kind)
            {
                case OpKind.Dword:
                    return Reg.GetDword(Hive, Path, Name, int.MinValue) == Dword;
                case OpKind.String:
                case OpKind.ExpandString:
                    return string.Equals(Reg.GetString(Hive, Path, Name, "\u0000"), Text, StringComparison.Ordinal);
                case OpKind.Binary:
                    return Reg.Snapshot(Hive, Path, Name) == "BINARY|" + Reg.Hex(Bytes);
                case OpKind.MultiString:
                    return Reg.Snapshot(Hive, Path, Name) == "MULTI|" + Text;
                case OpKind.Delete:
                    return !Reg.ValueExists(Hive, Path, Name);
                default:
                    return false;
            }
        }
    }

    public sealed class Tweak
    {
        public string Id = "";
        public string Name = "";
        public string Category = "";
        public string What = "";
        public string Why = "";
        public string Breaks = "";
        public Risk Risk = Risk.Safe;
        public bool NeedsReboot;
        public bool Recommended = true;

        /// <summary>
        /// A one-off job (clear a cache, run DISM) rather than a setting. There is
        /// nothing to be "on", so the app shows a Run button instead of a switch.
        /// </summary>
        public bool OneShot;

        /// <summary>Switches off a security feature (Defender, firewall, UAC, updates...).</summary>
        public bool LowersSecurity;

        /// <summary>Ids of tweaks that contradict this one.</summary>
        public List<string> Conflicts = new List<string>();

        /// <summary>The same tweaks by display name, for showing to people.</summary>
        public List<string> ConflictNames = new List<string>();

        public List<RegOp> Ops = new List<RegOp>();

        // Anything that isn't a plain registry write: services, powercfg, bcdedit,
        // deleting files. Null when the tweak is registry-only.
        public Action ApplyExtra;
        public Action RevertExtra;
        public Func<bool> ExtraProbe;

        /// <summary>True when the tweak deletes something that can't be put back.</summary>
        public bool Irreversible
        {
            get { return Breaks.IndexOf("irreversible", StringComparison.OrdinalIgnoreCase) >= 0; }
        }

        public bool IsApplied()
        {
            if (OneShot) return false;
            if (ExtraProbe != null)
            {
                try { return ExtraProbe(); }
                catch { return false; }
            }
            if (Ops.Count == 0) return false;
            for (int i = 0; i < Ops.Count; i++)
                if (!Ops[i].Matches()) return false;
            return true;
        }

        public string RiskLabel
        {
            get
            {
                switch (Risk)
                {
                    case Risk.Safe: return "SAFE";
                    case Risk.Moderate: return "MOD";
                    default: return "AGGR";
                }
            }
        }
    }
}
