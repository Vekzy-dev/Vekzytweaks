using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace VekzyTweaks
{
    /// <summary>
    /// The original set of tweaks. Each one says exactly which registry values it
    /// writes, what it costs and what it breaks. Nothing gets written blind: the
    /// engine saves the old value first, so switching a tweak off puts it back
    /// exactly how it was.
    /// </summary>
    public static class Catalog
    {
        public const string CatGaming = "Gaming";
        public const string CatLatency = "Latency";
        public const string CatNetwork = "Network";
        public const string CatPower = "Power";
        public const string CatMemory = "Memory";
        public const string CatServices = "Services";
        public const string CatPrivacy = "Privacy";
        public const string CatVisual = "Visual";
        public const string CatBoot = "Boot";
        public const string CatStorage = "Storage";
        public const string CatUpdates = "Updates";
        public const string CatExtreme = "Extreme";
        public const string CatDebloat = "Debloat";
        public const string CatExplorer = "Explorer";
        public const string CatTaskbar = "Taskbar";

        public static readonly string[] Categories = new string[]
        {
            CatGaming, CatLatency, CatNetwork, CatPower, CatMemory,
            CatServices, CatPrivacy, CatVisual, CatExplorer, CatTaskbar, CatBoot, CatStorage,
            CatUpdates, CatExtreme, CatDebloat
        };

        // ------------------------------------------------------------------ paths

        private const string PGraphics = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
        private const string PGameConfig = @"System\GameConfigStore";
        private const string PGameDvr = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
        private const string PGameBar = @"Software\Microsoft\GameBar";
        private const string PMouse = @"Control Panel\Mouse";
        private const string PKeyboard = @"Control Panel\Keyboard";
        private const string PDesktop = @"Control Panel\Desktop";
        private const string PWindowMetrics = @"Control Panel\Desktop\WindowMetrics";
        private const string PMultimedia = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        private const string PMm = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
        private const string PPrefetch = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters";
        private const string PPriority = @"SYSTEM\CurrentControlSet\Control\PriorityControl";
        private const string PTcpip = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters";
        private const string PTcpipIf = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        private const string PNicClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
        private const string PGpuClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        private const string PDataCollection = @"SOFTWARE\Policies\Microsoft\Windows\DataCollection";
        private const string PCloudContent = @"SOFTWARE\Policies\Microsoft\Windows\CloudContent";
        private const string PExplorerAdv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string PExplorerSerialize = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize";
        private const string PContentDelivery = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
        private const string PSearchPolicy = @"SOFTWARE\Policies\Microsoft\Windows\Windows Search";
        private const string PSearchUser = @"Software\Microsoft\Windows\CurrentVersion\Search";
        private const string PFileSystem = @"SYSTEM\CurrentControlSet\Control\FileSystem";
        private const string PServices = @"SYSTEM\CurrentControlSet\Services";

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct SystemPowerStatus
        {
            public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
            public int BatteryLifeTime, BatteryFullLifeTime;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool GetSystemPowerStatus(out SystemPowerStatus s);

        private static int _battery = -1;

        /// <summary>
        /// True on laptops and anything else with a battery. Used to keep battery-side
        /// power settings and hibernation alone: a laptop needs hibernation to save
        /// your work when the battery runs flat.
        /// </summary>
        internal static bool HasBattery
        {
            get
            {
                if (_battery < 0)
                {
                    SystemPowerStatus s;
                    // 128 = no system battery, 255 = unknown
                    _battery = GetSystemPowerStatus(out s) && s.BatteryFlag != 128 && s.BatteryFlag != 255 ? 1 : 0;
                }
                return _battery == 1;
            }
        }

        /// <summary>The drive Windows is on. Not always C:.</summary>
        internal static string SystemDrive
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("SystemDrive");
                return string.IsNullOrEmpty(d) ? "C:" : d.TrimEnd('\\');
            }
        }

        /// <summary>
        /// Fixed pagefile on the Windows drive. Hard-coding C: left a PC with Windows
        /// on another drive with no pagefile at all. The cap is 8 GB on PCs with
        /// plenty of RAM, 16 GB at 16 GB and under, where a big game can genuinely
        /// need the commit space and would otherwise crash with "out of memory".
        /// </summary>
        internal static string PageFileSpec
        {
            get { return SystemDrive + @"\pagefile.sys 4096 " + PageFileMaxGb * 1024; }
        }

        private static int PageFileMaxGb
        {
            get
            {
                double gb = 0;
                try { gb = Memory.Read().InstalledGb; } catch { }
                return gb > 0 && gb <= 16.5 ? 16 : 8;
            }
        }

        // ------------------------------------------------------------------ builder

        internal static Tweak Mk(string id, string cat, Risk risk, string name,
                               string what, string why, string breaks,
                               bool reboot, bool recommended, params RegOp[] ops)
        {
            Tweak t = new Tweak();
            t.Id = id;
            t.Category = cat;
            t.Risk = risk;
            t.Name = name;
            t.What = what;
            t.Why = why;
            t.Breaks = breaks;
            t.NeedsReboot = reboot;
            t.Recommended = recommended;
            t.Ops.AddRange(ops);
            return t;
        }

        internal static Tweak Service(string id, string cat, Risk risk, string svc,
                                     string name, string what, string breaks, bool recommended)
        {
            Tweak t = new Tweak();
            t.Id = id;
            t.Category = cat;
            t.Risk = risk;
            t.Name = name;
            t.What = what;
            t.Why = "Removes a resident process, its RAM, and its periodic wakeups.";
            t.Breaks = breaks;
            t.Recommended = recommended;
            t.Ops.Add(RegOp.D("HKLM", PServices + "\\" + svc, "Start", 4));
            t.ApplyExtra = delegate { Shell.Sc("stop \"" + svc + "\""); };
            t.RevertExtra = delegate { Shell.Sc("start \"" + svc + "\""); };
            return t;
        }

        /// <summary>
        /// AC and DC index of one power setting on the active plan, or null. Takes the
        /// last two hex numbers in powercfg's output (always AC then DC), so it works
        /// in any language and never mistakes the "maximum possible setting" line for
        /// the current value.
        /// </summary>
        internal static int[] PowerIndexes(string sub, string setting)
        {
            ShellResult r = Shell.PowerCfg("/query SCHEME_CURRENT " + sub + " " + setting);
            if (!r.Ok) return null;
            List<int> hex = new List<int>();
            string s = r.StdOut;
            int at = 0;
            while ((at = s.IndexOf("0x", at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = at + 2;
                while (end < s.Length && Uri.IsHexDigit(s[end])) end++;
                int v;
                if (end > at + 2 && int.TryParse(s.Substring(at + 2, end - at - 2),
                        System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out v))
                    hex.Add(v);
                at = end;
            }
            return hex.Count >= 2 ? new int[] { hex[hex.Count - 2], hex[hex.Count - 1] } : null;
        }

        /// <summary>
        /// Sets one power setting on AC and battery, remembering both old values so
        /// switching the tweak off puts them back. Before this, these tweaks had no
        /// undo at all. On a laptop only the plugged-in side changes: battery stays
        /// on Windows' own settings, so the laptop doesn't cook itself in a bag.
        /// </summary>
        internal static void PowerAcDc(Tweak t, string sub, string setting, int value, Action extra)
        {
            string key = "pwr2:" + t.Id;
            t.ExtraProbe = delegate
            {
                int[] v = PowerIndexes(sub, setting);
                return v != null && v[0] == value;
            };
            t.ApplyExtra = delegate
            {
                int[] v = PowerIndexes(sub, setting);
                if (v != null && State.Get(key, "") == "")
                {
                    State.Set(key, v[0] + "," + v[1]);
                    State.Save();
                }
                Shell.PowerCfg("/setacvalueindex SCHEME_CURRENT " + sub + " " + setting + " " + value);
                if (!HasBattery)
                    Shell.PowerCfg("/setdcvalueindex SCHEME_CURRENT " + sub + " " + setting + " " + value);
                Shell.PowerCfg("/setactive SCHEME_CURRENT");
                if (extra != null) extra();
            };
            t.RevertExtra = delegate
            {
                string[] p = State.Get(key, "").Split(',');
                if (p.Length != 2) return;
                Shell.PowerCfg("/setacvalueindex SCHEME_CURRENT " + sub + " " + setting + " " + p[0]);
                Shell.PowerCfg("/setdcvalueindex SCHEME_CURRENT " + sub + " " + setting + " " + p[1]);
                Shell.PowerCfg("/setactive SCHEME_CURRENT");
                State.Remove(key);
                State.Save();
            };
        }

        internal static void EachSubKey(string hive, string parent, Action<string, RegistryKey> action)
        {
            try
            {
                using (RegistryKey root = Reg.Root(hive).OpenSubKey(parent, false))
                {
                    if (root == null) return;
                    string[] names = root.GetSubKeyNames();
                    for (int i = 0; i < names.Length; i++)
                    {
                        RegistryKey sub = null;
                        try
                        {
                            sub = root.OpenSubKey(names[i], false);
                            if (sub != null) action(names[i], sub);
                        }
                        catch { }
                        finally { if (sub != null) sub.Dispose(); }
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("enum " + parent + ": " + ex.Message); }
        }

        // ------------------------------------------------------------------ build

        public static List<Tweak> Build()
        {
            List<Tweak> list = new List<Tweak>();

            BuildGaming(list);
            BuildLatency(list);
            BuildNetwork(list);
            BuildPower(list);
            BuildMemory(list);
            BuildServices(list);
            BuildPrivacy(list);
            BuildVisual(list);
            BuildBoot(list);
            BuildStorage(list);
            CatalogExtra.Build(list);
            CatalogDebloat.Build(list);
            CatalogVekzy.Build(list);
            CatalogLean.Build(list);
            CatalogVekzy.Finish(list);

            return list;
        }

        // ================================================================ GAMING

        private static void BuildGaming(List<Tweak> l)
        {
            l.Add(Mk("game-dvr", CatGaming, Risk.Safe,
                "Disable Game DVR capture",
                "Turns off the background gameplay recorder that constantly buffers the last 30 seconds of frames.",
                "The recorder keeps a rolling encode running during every game. Killing it removes a steady GPU and disk load.",
                "Xbox Game Bar capture (Win+Alt+R) stops working.",
                false, true,
                RegOp.D("HKCU", PGameDvr, "AppCaptureEnabled", 0),
                RegOp.D("HKCU", PGameConfig, "GameDVR_Enabled", 0)));

            l.Add(Mk("game-dvr-policy", CatGaming, Risk.Safe,
                "Block Game DVR at policy level",
                "Writes the machine-wide policy so the recorder cannot be re-enabled by an app.",
                "Stops the OS from turning the encoder back on after a store update.",
                "Nothing user-facing.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0)));

            l.Add(Mk("gamebar-off", CatGaming, Risk.Safe,
                "Disable Game Bar overlay",
                "Kills the overlay panel and its startup panel.",
                "The overlay hooks every game's swap chain even when hidden. Removing it removes an injected layer.",
                "Win+G does nothing.",
                false, true,
                RegOp.D("HKCU", PGameBar, "UseNexusForGameBarEnabled", 0),
                RegOp.D("HKCU", PGameBar, "ShowStartupPanel", 0)));
            // AutoGameModeEnabled belongs to "Keep Windows Game Mode on" only; with it
            // here too, undoing this tweak also reset Game Mode.

            l.Add(Mk("fullscreen-exclusive", CatGaming, Risk.Safe,
                "Prefer true fullscreen",
                "Disables the fullscreen-optimisation shim that silently converts exclusive fullscreen into borderless.",
                "Exclusive fullscreen bypasses DWM composition, which cuts one frame of input latency and lets the GPU flip directly.",
                "Alt+Tab is slower in some games. A few games that only support borderless are unaffected.",
                false, true,
                RegOp.D("HKCU", PGameConfig, "GameDVR_FSEBehaviorMode", 2),
                RegOp.D("HKCU", PGameConfig, "GameDVR_HonorUserFSEBehaviorMode", 1),
                RegOp.D("HKCU", PGameConfig, "GameDVR_DXGIHonorFSEWindowsCompatible", 1),
                RegOp.D("HKCU", PGameConfig, "GameDVR_EFSEFeatureFlags", 0)));

            l.Add(Mk("hags", CatGaming, Risk.Moderate,
                "Hardware-accelerated GPU scheduling",
                "Hands frame scheduling to the GPU's own queue instead of the CPU's software scheduler.",
                "Removes a CPU-side submission bottleneck; measurable on high-refresh displays.",
                "Needs a reboot. Very old drivers may stutter - revert if so.",
                true, true,
                RegOp.D("HKLM", PGraphics, "HwSchMode", 2)));

            l.Add(Mk("gpu-priority", CatGaming, Risk.Safe,
                "GPU scheduler priority boost",
                "Raises the graphics driver's thread priority class.",
                "Submission threads get scheduled ahead of background work.",
                "Nothing user-facing.",
                true, true,
                RegOp.D("HKLM", PGraphics, "SchedulerThreadPriority", 1)));

            l.Add(Mk("nvidia-maxperf", CatGaming, Risk.Moderate,
                "NVIDIA: force maximum performance",
                "Disables PowerMizer downclocking on every NVIDIA display adapter.",
                "Stops the driver from dropping clocks between frames, which is the cause of most 1% low drops.",
                "Idle power draw and temperatures rise. Laptop battery life drops noticeably.",
                true, true));

            Tweak nv = l[l.Count - 1];
            nv.ExtraProbe = delegate
            {
                // DisableDynamicPstate is only ever written by this tweak. The old probe
                // looked at PowerMizerEnable, which revert also set to 1, so the switch
                // still showed "on" after you turned it off.
                bool any = false;
                EachSubKey("HKLM", PGpuClass, delegate(string name, RegistryKey k)
                {
                    string desc = "";
                    try { desc = Convert.ToString(k.GetValue("DriverDesc", "")); } catch { }
                    if (desc.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) return;
                    object v = null;
                    try { v = k.GetValue("DisableDynamicPstate", null); } catch { }
                    if (v != null && Convert.ToInt32(v) == 1) any = true;
                });
                return any;
            };
            nv.ApplyExtra = delegate
            {
                EachSubKey("HKLM", PGpuClass, delegate(string name, RegistryKey k)
                {
                    string desc = "";
                    try { desc = Convert.ToString(k.GetValue("DriverDesc", "")); } catch { }
                    if (desc.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) return;
                    using (RegistryKey w = Reg.Root("HKLM").OpenSubKey(PGpuClass + "\\" + name, true))
                    {
                        if (w == null) return;
                        w.SetValue("PowerMizerEnable", 1, RegistryValueKind.DWord);
                        w.SetValue("PowerMizerLevel", 1, RegistryValueKind.DWord);
                        w.SetValue("PowerMizerLevelAC", 1, RegistryValueKind.DWord);
                        w.SetValue("PerfLevelSrc", 0x2222, RegistryValueKind.DWord);
                        w.SetValue("DisableDynamicPstate", 1, RegistryValueKind.DWord);
                    }
                });
                Shell.Run("nvidia-smi.exe", "-pm 1", 15000);
            };
            nv.RevertExtra = delegate
            {
                EachSubKey("HKLM", PGpuClass, delegate(string name, RegistryKey k)
                {
                    string desc = "";
                    try { desc = Convert.ToString(k.GetValue("DriverDesc", "")); } catch { }
                    if (desc.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) return;
                    using (RegistryKey w = Reg.Root("HKLM").OpenSubKey(PGpuClass + "\\" + name, true))
                    {
                        if (w == null) return;
                        // The driver ships without any of these; removing them puts it
                        // back to its own defaults instead of guessed values.
                        foreach (string v in new string[] { "PowerMizerEnable", "PowerMizerLevel", "PowerMizerLevelAC", "PerfLevelSrc", "DisableDynamicPstate" })
                            try { w.DeleteValue(v, false); } catch { }
                    }
                });
                Shell.Run("nvidia-smi.exe", "-pm 0", 15000);
            };

            l.Add(Mk("game-mode", CatGaming, Risk.Safe,
                "Keep Windows Game Mode on",
                "Game Mode reserves CPU and GPU time for the foreground game and suppresses background updates.",
                "This is one of the few Microsoft features that genuinely helps frame pacing. Left on deliberately.",
                "Nothing.",
                false, true,
                RegOp.D("HKCU", PGameBar, "AutoGameModeEnabled", 1),
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\PolicyManager\default\ApplicationManagement\AllowGameDVR",
                        "value", 0)));
        }

        // =============================================================== LATENCY

        private static void BuildLatency(List<Tweak> l)
        {
            l.Add(Mk("mouse-accel", CatLatency, Risk.Safe,
                "Disable mouse acceleration",
                "Removes the OS pointer ballistics curve so pointer movement is 1:1 with the sensor.",
                "The single biggest aim consistency change available at OS level. No curve means no muscle-memory relearning.",
                "Nothing. This is what every competitive player runs.",
                false, true,
                RegOp.S("HKCU", PMouse, "MouseSpeed", "0"),
                RegOp.S("HKCU", PMouse, "MouseThreshold1", "0"),
                RegOp.S("HKCU", PMouse, "MouseThreshold2", "0")));

            l.Add(Mk("mouse-sens", CatLatency, Risk.Safe,
                "Mouse sensitivity to 10/10",
                "Sets the Windows pointer multiplier to the neutral notch.",
                "Any value below 10 applies a software scale on top of raw input. 10 passes the sensor delta through.",
                "Cursor feels faster until you retune your in-game sens.",
                false, true,
                RegOp.S("HKCU", PMouse, "MouseSensitivity", "10")));

            l.Add(Mk("kbd-repeat", CatLatency, Risk.Safe,
                "Keyboard repeat to fastest",
                "Sets the delay to zero and the repeat rate to maximum.",
                "Removes the dead window before a held key starts repeating - felt in movement and text.",
                "Nothing.",
                false, true,
                RegOp.S("HKCU", PKeyboard, "KeyboardDelay", "0"),
                RegOp.S("HKCU", PKeyboard, "KeyboardSpeed", "31")));

            l.Add(Mk("win32-priority", CatLatency, Risk.Moderate,
                "Foreground priority split",
                "Gives the game or app you are using longer, steadier slices of CPU time than background programs.",
                "Background threads get fewer slices, the foreground process gets longer uninterrupted runs.",
                "Background file copies and renders take slightly longer.",
                true, true,
                RegOp.D("HKLM", PPriority, "Win32PrioritySeparation", 38)));

            l.Add(Mk("mm-responsiveness", CatLatency, Risk.Moderate,
                "MMCSS responsiveness",
                "Drops the reserved multimedia slice from 20% to 10% and disables network throttling in the same profile.",
                "20% of the CPU is held back for multimedia at all times. Halving it returns headroom to games.",
                "At 0% audio can crackle under load. 10 keeps the audio thread fed.",
                true, true,
                RegOp.D("HKLM", PMultimedia, "SystemResponsiveness", 10),
                RegOp.D("HKLM", PMultimedia, "NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF))));

            l.Add(Mk("mm-games-task", CatLatency, Risk.Safe,
                "Tune the Games MMCSS task",
                "Raises the Games multimedia task to the highest scheduling priority with exclusive CPU access.",
                "The Games profile is what the OS applies to a fullscreen title. Higher priority, no sharing.",
                "Nothing user-facing.",
                true, true,
                RegOp.D("HKLM", PMultimedia + @"\Tasks\Games", "Affinity", 0),
                RegOp.D("HKLM", PMultimedia + @"\Tasks\Games", "Background Only", 0),
                RegOp.D("HKLM", PMultimedia + @"\Tasks\Games", "Clock Rate", 10000),
                RegOp.D("HKLM", PMultimedia + @"\Tasks\Games", "GPU Priority", 8),
                RegOp.D("HKLM", PMultimedia + @"\Tasks\Games", "Priority", 6),
                RegOp.S("HKLM", PMultimedia + @"\Tasks\Games", "Scheduling Category", "High"),
                RegOp.S("HKLM", PMultimedia + @"\Tasks\Games", "SFIO Priority", "High")));

            l.Add(Mk("usb-suspend", CatLatency, Risk.Safe,
                "Disable USB selective suspend",
                "Stops the OS from powering down idle USB ports.",
                "A suspended mouse or keyboard takes 8-30 ms to wake. That is visible input delay.",
                "Laptop battery life drops a little.",
                true, true));

            PowerAcDc(l[l.Count - 1], "2a737441-1930-4402-8d77-b2bebba308a3", "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", 0, null);

            l.Add(Mk("idle-timer", CatLatency, Risk.Safe,
                "Raise the OS timer frequency",
                "Sets the minimum timer resolution floor so the scheduler wakes at 0.5 ms instead of 15.6 ms.",
                "The default 15.6 ms tick quantises every timed operation, including input polling wakeups.",
                "Marginal extra idle power draw.",
                true, true,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel",
                        "GlobalTimerResolutionRequests", 1)));
        }

        // =============================================================== NETWORK

        private static void BuildNetwork(List<Tweak> l)
        {
            l.Add(Mk("nagle-off", CatNetwork, Risk.Safe,
                "Disable Nagle's algorithm",
                "Sends small network packets right away instead of waiting to bundle them, on every network adapter.",
                "Nagle batches small packets up to 200 ms waiting for an ACK. In games and voice that is pure added latency.",
                "Slightly more packets on the wire. No user-visible downside on a normal connection.",
                true, true));

            Tweak nagle = l[l.Count - 1];
            nagle.ApplyExtra = delegate
            {
                EachSubKey("HKLM", PTcpipIf, delegate(string name, RegistryKey k)
                {
                    if (!name.StartsWith("{", StringComparison.Ordinal)) return;
                    using (RegistryKey w = Reg.Root("HKLM").OpenSubKey(PTcpipIf + "\\" + name, true))
                    {
                        if (w == null) return;
                        w.SetValue("TcpAckFrequency", 1, RegistryValueKind.DWord);
                        w.SetValue("TCPNoDelay", 1, RegistryValueKind.DWord);
                        w.SetValue("TcpDelAckTicks", 0, RegistryValueKind.DWord);
                    }
                });
            };
            nagle.ExtraProbe = delegate
            {
                bool any = false;
                EachSubKey("HKLM", PTcpipIf, delegate(string name, RegistryKey k)
                {
                    if (!name.StartsWith("{", StringComparison.Ordinal)) return;
                    object v = null;
                    try { v = k.GetValue("TCPNoDelay", null); } catch { }
                    if (v != null && Convert.ToInt32(v) == 1) any = true;
                });
                return any;
            };
            nagle.RevertExtra = delegate
            {
                EachSubKey("HKLM", PTcpipIf, delegate(string name, RegistryKey k)
                {
                    if (!name.StartsWith("{", StringComparison.Ordinal)) return;
                    using (RegistryKey w = Reg.Root("HKLM").OpenSubKey(PTcpipIf + "\\" + name, true))
                    {
                        if (w == null) return;
                        try { w.DeleteValue("TcpAckFrequency", false); } catch { }
                        try { w.DeleteValue("TCPNoDelay", false); } catch { }
                        try { w.DeleteValue("TcpDelAckTicks", false); } catch { }
                    }
                });
            };

            l.Add(Mk("tcp-global", CatNetwork, Risk.Safe,
                "TCP stack to latency profile",
                "Receive-side scaling on, auto-tuning normal, ECN off, timestamps off, chimney off.",
                "The Windows default tuning targets throughput. This targets round-trip time on a single stream.",
                "Large multi-gigabit transfers may peak slightly lower.",
                true, true));

            Tweak tcp = l[l.Count - 1];
            tcp.ApplyExtra = delegate
            {
                Shell.Cmd("netsh int tcp set global autotuninglevel=normal");
                Shell.Cmd("netsh int tcp set global rss=enabled");
                Shell.Cmd("netsh int tcp set global ecncapability=disabled");
                Shell.Cmd("netsh int tcp set global timestamps=disabled");
                Shell.Cmd("netsh int tcp set global chimney=disabled");
                Shell.Cmd("netsh int tcp set global netdma=disabled");
                Shell.Cmd("netsh int tcp set global rsc=enabled");
                Shell.Cmd("netsh int tcp set global dca=enabled");
                Shell.Cmd("netsh int tcp set heuristics disabled");
            };
            tcp.RevertExtra = delegate
            {
                Shell.Cmd("netsh int tcp set heuristics default");
                Shell.Cmd("netsh int tcp set global autotuninglevel=normal");
                Shell.Cmd("netsh int tcp set global ecncapability=default");
                Shell.Cmd("netsh int tcp set global timestamps=default");
                Shell.Cmd("netsh int tcp set global chimney=default");
                Shell.Cmd("netsh int tcp set global rsc=default");
            };

            l.Add(Mk("tcp-params", CatNetwork, Risk.Safe,
                "TCP parameter tuning",
                "DefaultTTL 64, Tcp1323Opts enabled, max ports raised.",
                "More ephemeral ports means fewer collisions when Discord, a launcher, and a game all open sockets at once.",
                "Nothing user-facing.",
                true, true,
                RegOp.D("HKLM", PTcpip, "DefaultTTL", 64),
                RegOp.D("HKLM", PTcpip, "Tcp1323Opts", 1),
                RegOp.D("HKLM", PTcpip, "MaxUserPort", 65534),
                RegOp.D("HKLM", PTcpip, "TcpTimedWaitDelay", 30)));

            l.Add(Mk("wifi-powersave", CatNetwork, Risk.Safe,
                "Disable Wi-Fi power saving",
                "Sets the wireless adapter power mode to maximum performance on AC and battery.",
                "Wi-Fi power save parks the radio between beacons, which shows up as periodic 50-200 ms latency spikes.",
                "Battery life on a laptop drops.",
                true, true));

            // SUB_WIRELESS / Power Saving Mode = maximum performance (0)
            PowerAcDc(l[l.Count - 1], "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1", "12bbebe6-58d6-4636-95bb-3217ef867c1a", 0, delegate
            {
                Shell.Ps("Get-NetAdapter -Physical | ForEach-Object { try { Set-NetAdapterPowerManagement -Name $_.Name -AllowComputerToTurnOffDevice Disabled -ErrorAction Stop } catch { } }");
            });

            l.Add(Mk("nic-powersave", CatNetwork, Risk.Safe,
                "Disable NIC power management",
                "Sets PnPCapabilities on every network adapter so Windows cannot power it down to save energy.",
                "A powered-down NIC takes tens of milliseconds to come back, and drops packets while it does.",
                "Nothing user-facing.",
                true, true));

            Tweak nic = l[l.Count - 1];
            nic.ApplyExtra = delegate
            {
                EachSubKey("HKLM", PNicClass, delegate(string name, RegistryKey k)
                {
                    string desc = "";
                    try { desc = Convert.ToString(k.GetValue("DriverDesc", "")); } catch { }
                    if (desc.Length == 0) return;
                    using (RegistryKey w = Reg.Root("HKLM").OpenSubKey(PNicClass + "\\" + name, true))
                    {
                        if (w == null) return;
                        w.SetValue("PnPCapabilities", 24, RegistryValueKind.DWord);
                    }
                });
            };
            nic.ExtraProbe = delegate
            {
                bool any = false;
                EachSubKey("HKLM", PNicClass, delegate(string name, RegistryKey k)
                {
                    string desc = "";
                    try { desc = Convert.ToString(k.GetValue("DriverDesc", "")); } catch { }
                    if (desc.Length == 0) return;
                    object v = null;
                    try { v = k.GetValue("PnPCapabilities", null); } catch { }
                    if (v != null && Convert.ToInt32(v) == 24) any = true;
                });
                return any;
            };
            nic.RevertExtra = delegate
            {
                EachSubKey("HKLM", PNicClass, delegate(string name, RegistryKey k)
                {
                    string desc = "";
                    try { desc = Convert.ToString(k.GetValue("DriverDesc", "")); } catch { }
                    if (desc.Length == 0) return;
                    using (RegistryKey w = Reg.Root("HKLM").OpenSubKey(PNicClass + "\\" + name, true))
                    {
                        if (w == null) return;
                        try { w.DeleteValue("PnPCapabilities", false); } catch { }
                    }
                });
            };

            l.Add(Mk("delivery-opt", CatNetwork, Risk.Safe,
                "Disable Delivery Optimization upload",
                "Stops Windows from seeding updates to other PCs over your connection.",
                "Uploads compete with game traffic on the same uplink.",
                "Windows Update downloads only from Microsoft.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0)));

            l.Add(Mk("teredo-off", CatNetwork, Risk.Moderate,
                "Disable Teredo tunnelling",
                "Stops the IPv6-over-IPv4 tunnel service.",
                "Teredo adds an encapsulation hop when it is picked over native IPv6.",
                "Some peer-to-peer games that rely on Teredo for NAT traversal lose connectivity.",
                true, false));

            Tweak teredo = l[l.Count - 1];
            teredo.ApplyExtra = delegate { Shell.Cmd("netsh int teredo set state disabled"); };
            teredo.RevertExtra = delegate { Shell.Cmd("netsh int teredo set state type=default"); };
            teredo.ExtraProbe = delegate
            {
                ShellResult r = Shell.Cmd("netsh int teredo show state");
                return r.StdOut.IndexOf("disabled", StringComparison.OrdinalIgnoreCase) >= 0;
            };

            l.Add(Mk("dns-fast", CatNetwork, Risk.Moderate,
                "Set Cloudflare DNS",
                "Points every active adapter at 1.1.1.1 and 1.0.0.1.",
                "Cloudflare resolves faster than most ISP resolvers, which cuts the wait before a connection starts.",
                "Overrides any DNS you set manually or by your router. Revert restores the previous servers.",
                false, false));

            Tweak dns = l[l.Count - 1];
            dns.ApplyExtra = delegate
            {
                Shell.Ps(
                    "Get-DnsClientServerAddress -AddressFamily IPv4 | Where-Object { $_.ServerAddresses.Count -gt 0 } | ForEach-Object {\r\n" +
                    "  $key = 'HKLM:\\SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces\\' + $_.InterfaceAlias\r\n" +
                    "  Set-DnsClientServerAddress -InterfaceIndex $_.InterfaceIndex -ServerAddresses ('1.1.1.1','1.0.0.1') -ErrorAction SilentlyContinue\r\n" +
                    "}");
            };
            dns.ExtraProbe = delegate
            {
                ShellResult r = Shell.Ps(
                    "(Get-DnsClientServerAddress -AddressFamily IPv4 | Where-Object { $_.ServerAddresses -contains '1.1.1.1' } | Measure-Object).Count");
                int n;
                return int.TryParse(r.Trimmed, out n) && n > 0;
            };
            dns.RevertExtra = delegate
            {
                Shell.Ps("Get-NetAdapter -Physical | ForEach-Object { try { Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ResetServerAddresses -ErrorAction Stop } catch { } }");
            };
        }

        // ================================================================ POWER

        private static void BuildPower(List<Tweak> l)
        {
            l.Add(Mk("power-plan", CatPower, Risk.Safe,
                "Ultimate Performance power plan",
                "Duplicates and activates the hidden Ultimate Performance scheme.",
                "Removes every latency-oriented power decision the balanced plan makes, including core parking heuristics.",
                "Higher idle power draw. Hidden by default on battery-powered systems.",
                false, true));

            Tweak plan = l[l.Count - 1];
            plan.ExtraProbe = delegate
            {
                ShellResult r = Shell.PowerCfg("/getactivescheme");
                return r.StdOut.IndexOf("e9a42b02-d5df-448d-aa00-03f14749eb61", StringComparison.OrdinalIgnoreCase) >= 0;
            };
            plan.ApplyExtra = delegate
            {
                string prior = State.Get("power.prior", "");
                if (prior.Length == 0)
                {
                    ShellResult cur = Shell.PowerCfg("/getactivescheme");
                    int g = cur.StdOut.IndexOf('{');
                    if (g >= 0)
                    {
                        int end = cur.StdOut.IndexOf('}', g);
                        if (end > g) State.Set("power.prior", cur.StdOut.Substring(g, end - g + 1));
                    }
                    State.Save();
                }

                ShellResult dup = Shell.PowerCfg("-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61");
                string guid = null;
                int i = dup.StdOut.IndexOf("GUID:", StringComparison.OrdinalIgnoreCase);
                if (i >= 0)
                {
                    string rest = dup.StdOut.Substring(i + 5).Trim();
                    int nl = rest.IndexOfAny(new char[] { '\r', '\n', ' ' });
                    guid = nl > 0 ? rest.Substring(0, nl) : rest;
                }
                if (guid == null || guid.Length < 30)
                {
                    // Ultimate Performance is unavailable on some SKUs; High Performance is the floor.
                    Shell.PowerCfg("/setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
                    Logger.Warn("ultimate plan unavailable, fell back to high performance");
                    return;
                }
                Shell.PowerCfg("/setactive " + guid);
                State.Set("power.ultimate", guid);
                State.Save();
            };
            plan.RevertExtra = delegate
            {
                string prior = State.Get("power.prior", "");
                if (prior.Length > 0) Shell.PowerCfg("/setactive " + prior);
                else Shell.PowerCfg("/setactive 381b4222-f694-41f0-9685-ff5bb260df2e");
            };

            l.Add(Mk("core-parking", CatPower, Risk.Safe,
                "Disable core parking",
                "Sets the minimum unparked core count to 100% on AC and battery.",
                "A parked core takes microseconds to unpark. Under a bursty game load that shows as a frame-time spike.",
                "Idle power draw rises on laptops.",
                true, true));

            PowerAcDc(l[l.Count - 1], "SUB_PROCESSOR", "CPMINCORES", 100, null);

            l.Add(Mk("cpu-min-state", CatPower, Risk.Moderate,
                "CPU minimum state to 100%",
                "Pins the processor minimum performance state at 100%.",
                "Eliminates frequency ramp-up delay when a frame lands. The CPU is always ready.",
                "Idle temperature and power rise noticeably. Not for laptops on battery.",
                true, true,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\54533251-82be-4824-96c1-47b60b740d00\893dee8e-2bef-41e0-89c6-b55d0929964c",
                        "ValueMax", 100)));

            PowerAcDc(l[l.Count - 1], "SUB_PROCESSOR", "PROCTHROTTLEMIN", 100, null);

            l.Add(Mk("cpu-boost", CatPower, Risk.Safe,
                "Aggressive CPU boost",
                "Processor performance boost mode set to Aggressive.",
                "The CPU jumps straight to its top boost bin instead of stepping through the ladder.",
                "Higher peak temperatures under sustained load.",
                true, true));

            PowerAcDc(l[l.Count - 1], "SUB_PROCESSOR", "PERFBOOSTMODE", 2, null);

            l.Add(Mk("hibernate-off", CatPower, Risk.Moderate,
                "Disable hibernation",
                "Deletes hiberfil.sys and removes the hibernation state.",
                "hiberfil.sys is 40% of your RAM on disk, and the kernel reserves memory to be able to write it.",
                "Hibernate and Fast Startup stop working. Sleep still works.",
                false, true));

            Tweak hib = l[l.Count - 1];
            hib.ApplyExtra = delegate { Shell.PowerCfg("/hibernate off"); };
            hib.RevertExtra = delegate { Shell.PowerCfg("/hibernate on"); };
            hib.ExtraProbe = delegate
            {
                ShellResult r = Shell.PowerCfg("/a");
                return r.StdOut.IndexOf("Hibernation has not been enabled", StringComparison.OrdinalIgnoreCase) >= 0;
            };

            l.Add(Mk("no-sleep", CatPower, Risk.Moderate,
                "Disable idle sleep on AC",
                "Prevents the machine from sleeping or turning off the display while plugged in.",
                "Removes the resume path entirely from a gaming session.",
                "Screen stays on. Set your own timeout if you want it back.",
                false, false));

            Tweak sleep = l[l.Count - 1];
            sleep.ApplyExtra = delegate
            {
                Shell.PowerCfg("/change standby-timeout-ac 0");
                Shell.PowerCfg("/change hibernate-timeout-ac 0");
            };
            sleep.RevertExtra = delegate
            {
                Shell.PowerCfg("/change standby-timeout-ac 30");
                Shell.PowerCfg("/change hibernate-timeout-ac 180");
            };
            sleep.ExtraProbe = delegate
            {
                ShellResult r = Shell.PowerCfg("/query SCHEME_CURRENT SUB_SLEEP STANDBYIDLE");
                return r.StdOut.IndexOf("0x00000000", StringComparison.OrdinalIgnoreCase) >= 0;
            };
        }

        // =============================================================== MEMORY

        private static void BuildMemory(List<Tweak> l)
        {
            l.Add(Service("sysmain-off", CatMemory, Risk.Moderate, "SysMain",
                "Disable SysMain (Superfetch)",
                "Stops the prefetch engine that preloads frequently used data into RAM.",
                "App launches from cold are marginally slower on a hard drive. On an SSD the difference is unmeasurable.",
                true));

            l.Add(Mk("prefetch-off", CatMemory, Risk.Moderate,
                "Disable prefetch",
                "Stops Windows preloading apps it thinks you will open into memory.",
                "Windows scales the prefetch cache with installed RAM. On 32 GB it caches aggressively. This removes that.",
                "Slightly slower cold starts on spinning disks.",
                true, true,
                RegOp.D("HKLM", PPrefetch, "EnablePrefetcher", 0),
                RegOp.D("HKLM", PPrefetch, "EnableSuperfetch", 0)));

            l.Add(Mk("pagefile-fixed", CatMemory, Risk.Moderate,
                "Fixed pagefile (4-" + PageFileMaxGb + " GB)",
                "Keeps the pagefile between 4 and " + PageFileMaxGb + " GB on the Windows drive, instead of letting Windows size it to your RAM.",
                "Windows sets the pagefile to roughly RAM size. On 32 GB that is a 32 GB file and a 32 GB commit ceiling it plans around.",
                "A machine that genuinely exhausts 4 GB of commit will get out-of-memory warnings. Watch it if you run VMs.",
                true, true,
                RegOp.M("HKLM", PMm, "PagingFiles", PageFileSpec)));

            l.Add(Mk("large-cache-off", CatMemory, Risk.Safe,
                "Disable large system cache",
                "Keeps the file cache from swallowing RAM, and skips wiping the pagefile at every shutdown.",
                "Stops the file cache from growing to fill RAM and stops the slow shutdown pagefile wipe.",
                "Nothing user-facing.",
                true, true,
                RegOp.D("HKLM", PMm, "LargeSystemCache", 0),
                RegOp.D("HKLM", PMm, "ClearPageFileAtShutdown", 0)));

            l.Add(Mk("memory-8gb", CatMemory, Risk.Moderate,
                "8 GB memory profile",
                "Makes Windows manage memory like it would on an 8 GB PC: no preloading, SysMain off, fixed pagefile, small file cache, and no hibernation file on desktops (laptops keep it). Task Manager still shows your real RAM.",
                "Windows sizes its caches from installed RAM. On 32-64 GB it will happily hold 8-12 GB in standby. This makes every RAM-derived knob behave like an 8 GB box while Task Manager and every app still see the real amount.",
                "Standby cache shrinks, so returning to a closed app is slower. Nothing reports a wrong number.",
                true, true));

            Tweak m8 = l[l.Count - 1];
            // These go through the engine so it snapshots them first. They used to be
            // written straight from ApplyExtra, so undo never put any of them back,
            // including the pagefile size.
            m8.Ops.Add(RegOp.D("HKLM", PPrefetch, "EnablePrefetcher", 0));
            m8.Ops.Add(RegOp.D("HKLM", PPrefetch, "EnableSuperfetch", 0));
            m8.Ops.Add(RegOp.D("HKLM", PMm, "LargeSystemCache", 0));
            m8.Ops.Add(RegOp.D("HKLM", PMm, "ClearPageFileAtShutdown", 0));
            m8.Ops.Add(RegOp.D("HKLM", PMm, "DisablePagingExecutive", 0));
            m8.Ops.Add(RegOp.M("HKLM", PMm, "PagingFiles", PageFileSpec));
            m8.ExtraProbe = delegate
            {
                return Reg.GetDword("HKLM", PPrefetch, "EnablePrefetcher", 3) == 0 &&
                       Reg.GetDword("HKLM", PMm, "LargeSystemCache", 1) == 0 &&
                       Shell.Sc("qc SysMain").StdOut.IndexOf("DISABLED", StringComparison.OrdinalIgnoreCase) >= 0;
            };
            m8.ApplyExtra = delegate
            {
                // SessionPoolSize / SessionViewSize are no longer written: they are
                // 32-bit era values, and a 32 MB session view can run desktop heap
                // out with lots of windows open.
                Shell.Sc("config SysMain start= disabled");
                Shell.Sc("stop SysMain");
                // A laptop hibernates when the battery is nearly flat; without it the
                // PC just dies and unsaved work is gone. Desktops lose nothing.
                if (!HasBattery) Shell.PowerCfg("/hibernate off");
                Memory.PurgeStandbyList();
                Logger.Ok("8 GB memory profile applied");
            };
            m8.RevertExtra = delegate
            {
                Shell.Sc("config SysMain start= automatic");
                Shell.Sc("start SysMain");
                if (!HasBattery) Shell.PowerCfg("/hibernate on");
                Logger.Ok("8 GB memory profile reverted");
            };

            l.Add(Mk("trim-worksets", CatMemory, Risk.Safe,
                "Trim idle working sets",
                "Asks every running app to give back memory it is holding but not using right now.",
                "This is the action that actually lowers the 'In use' number in Task Manager without killing anything.",
                "The next access to a trimmed page faults it back in. One-off cost, nothing persistent.",
                false, false));

            Tweak trim = l[l.Count - 1];
            trim.OneShot = true;
            trim.ApplyExtra = delegate
            {
                Memory.FlushModifiedList();
                Memory.EmptyWorkingSets();
                Memory.PurgeStandbyList();
                Memory.TrimProcesses(null);
            };
        }

        // ============================================================= SERVICES

        private static void BuildServices(List<Tweak> l)
        {
            l.Add(Service("svc-diagtrack", CatServices, Risk.Safe, "DiagTrack",
                "Disable telemetry service",
                "Connected User Experiences and Telemetry.",
                "Diagnostic data stops being collected and uploaded.",
                true));

            l.Add(Service("svc-dmwappush", CatServices, Risk.Safe, "dmwappushservice",
                "Disable WAP push routing",
                "Device Management WAP Push Message Routing Service.",
                "Nothing user-facing.",
                true));

            l.Add(Service("svc-remote-registry", CatServices, Risk.Safe, "RemoteRegistry",
                "Disable remote registry",
                "Blocks remote registry access from the network.",
                "Remote registry tools stop working. Local regedit is unaffected.",
                true));

            l.Add(Service("svc-fax", CatServices, Risk.Safe, "Fax",
                "Disable fax service",
                "Removes the fax stack.",
                "Faxing stops. Nobody faxes.",
                true));

            l.Add(Service("svc-retaildemo", CatServices, Risk.Safe, "RetailDemo",
                "Disable retail demo mode",
                "Removes the store demo-mode service.",
                "Nothing user-facing.",
                true));

            l.Add(Service("svc-mapsbroker", CatServices, Risk.Safe, "MapsBroker",
                "Disable downloaded maps manager",
                "Stops the offline maps background service.",
                "Offline Maps app stops updating its cache. Online maps are unaffected.",
                true));

            l.Add(Service("svc-wmpnet", CatServices, Risk.Safe, "WMPNetworkSvc",
                "Disable media player network sharing",
                "Stops the WMP library sharing service.",
                "Media streaming to other devices from WMP stops.",
                true));

            l.Add(Service("svc-wersvc", CatServices, Risk.Moderate, "WerSvc",
                "Disable Windows Error Reporting",
                "Stops crash reports being generated and uploaded.",
                "Crash dumps are no longer written automatically. Manually created dumps still work.",
                true));

            l.Add(Service("svc-pcasvc", CatServices, Risk.Moderate, "PcaSvc",
                "Disable Program Compatibility Assistant",
                "Stops the compatibility checker from watching every process launch.",
                "Windows will not offer compatibility fixes for old apps.",
                true));

            l.Add(Service("svc-trx", CatServices, Risk.Moderate, "TrkWks",
                "Disable distributed link tracking",
                "Stops the service that tracks moved shortcuts and files.",
                "Shortcuts to moved files may break instead of self-healing.",
                false));

            l.Add(Service("svc-wsearch", CatServices, Risk.Aggressive, "WSearch",
                "Disable Windows Search indexer",
                "Stops the indexing service and its disk churn.",
                "Start menu search becomes slow and only matches file names. Outlook search breaks.",
                false));

            l.Add(Service("svc-spooler", CatServices, Risk.Aggressive, "Spooler",
                "Disable print spooler",
                "Removes the printing subsystem entirely.",
                "No printing. No PDF printers. Re-enable before you need it.",
                false));

            l.Add(Service("svc-xboxnet", CatServices, Risk.Aggressive, "XboxNetApiSvc",
                "Disable Xbox networking",
                "Stops the Xbox Live networking service.",
                "Game Pass titles and Xbox network multiplayer stop working.",
                false));
        }

        // ============================================================== PRIVACY

        private static void BuildPrivacy(List<Tweak> l)
        {
            l.Add(Mk("telemetry-policy", CatPrivacy, Risk.Safe,
                "Telemetry to Security only",
                "Sends Microsoft the minimum diagnostic data Windows allows.",
                "Stops the background upload and the diagnostic ETW sessions that ride along with it.",
                "Nothing user-facing. Windows Update still works.",
                false, true,
                RegOp.D("HKLM", PDataCollection, "AllowTelemetry", 0),
                RegOp.D("HKLM", PDataCollection, "MaxTelemetryAllowed", 0),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1)));

            l.Add(Mk("ad-id", CatPrivacy, Risk.Safe,
                "Disable advertising ID",
                "Turns off the per-user ad identifier.",
                "Stops apps from linking behaviour across sessions.",
                "Ads become less relevant. That is the point.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0)));

            l.Add(Mk("tailored", CatPrivacy, Risk.Safe,
                "Disable tailored experiences",
                "Stops Windows from using diagnostic data to personalise tips and ads.",
                "Nothing user-facing.",
                "Nothing.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy",
                        "TailoredExperiencesWithDiagnosticDataEnabled", 0)));

            l.Add(Mk("suggestions", CatPrivacy, Risk.Safe,
                "Disable app suggestions and tips",
                "Clears the content-delivery suggestion flags.",
                "Stops the silent install of promoted store apps and the tips that pop over games.",
                "Start menu stops showing suggested apps.",
                false, true,
                RegOp.D("HKCU", PContentDelivery, "SubscribedContent-338388Enabled", 0),
                RegOp.D("HKCU", PContentDelivery, "SubscribedContent-338389Enabled", 0),
                RegOp.D("HKCU", PContentDelivery, "SubscribedContent-353694Enabled", 0),
                RegOp.D("HKCU", PContentDelivery, "SubscribedContent-353696Enabled", 0),
                RegOp.D("HKCU", PContentDelivery, "SystemPaneSuggestionsEnabled", 0),
                RegOp.D("HKCU", PContentDelivery, "SilentInstalledAppsEnabled", 0),
                RegOp.D("HKCU", PContentDelivery, "PreInstalledAppsEnabled", 0),
                RegOp.D("HKCU", PContentDelivery, "OemPreInstalledAppsEnabled", 0)));

            l.Add(Mk("consumer-features", CatPrivacy, Risk.Safe,
                "Block consumer feature pushes",
                "Stops Windows installing promoted apps and pushing \"suggested\" content onto your PC.",
                "Stops Microsoft from pushing new apps and 'features' into an installed system.",
                "No new Spotlight or suggested content.",
                false, true,
                RegOp.D("HKLM", PCloudContent, "DisableWindowsConsumerFeatures", 1),
                RegOp.D("HKLM", PCloudContent, "DisableCloudOptimizedContent", 1),
                RegOp.D("HKLM", PCloudContent, "DisableConsumerAccountStateContent", 1)));

            l.Add(Mk("search-web", CatPrivacy, Risk.Safe,
                "Remove web results from search",
                "Disables Bing integration in the Start menu search.",
                "Every keystroke in Start currently fires a web request. Removing it makes search local and instant.",
                "Start menu search no longer returns web answers.",
                false, true,
                RegOp.D("HKCU", PSearchUser, "BingSearchEnabled", 0),
                RegOp.D("HKCU", PSearchUser, "CortanaConsent", 0),
                RegOp.D("HKLM", PSearchPolicy, "AllowCortana", 0),
                RegOp.D("HKLM", PSearchPolicy, "DisableWebSearch", 1),
                RegOp.D("HKLM", PSearchPolicy, "ConnectedSearchUseWeb", 0)));

            l.Add(Mk("activity-history", CatPrivacy, Risk.Safe,
                "Disable activity history",
                "Stops timeline activity from being recorded and uploaded.",
                "Removes a constant write to the activity store.",
                "Timeline is empty.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0)));

            l.Add(Mk("copilot-off", CatPrivacy, Risk.Moderate,
                "Disable Windows Copilot",
                "Turns off the Copilot integration and its taskbar entry.",
                "Copilot runs a background process and a web view. Removing it frees both.",
                "No Copilot in Windows. ChatGPT and other AI apps or websites are unaffected.",
                false, true,
                RegOp.D("HKCU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1),
                RegOp.D("HKCU", PExplorerAdv, "ShowCopilotButton", 0)));
        }

        // =============================================================== VISUAL

        private static void BuildVisual(List<Tweak> l)
        {
            l.Add(Mk("visual-fx", CatVisual, Risk.Safe,
                "Visual effects to best performance",
                "Switches off window animations and shadows, but keeps text smooth.",
                "Kills window shadows, fade animations and the DWM effects that composite every frame.",
                "UI looks flat. Fonts stay smooth.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 2),
                RegOp.B("HKCU", PDesktop, "UserPreferencesMask",
                        new byte[] { 0x90, 0x12, 0x03, 0x80, 0x10, 0x00, 0x00, 0x00 })));

            l.Add(Mk("transparency", CatVisual, Risk.Safe,
                "Disable transparency",
                "Turns off the acrylic blur behind Start, taskbar and menus.",
                "Every blur is a full-screen shader pass on the compositor. Off means the compositor does less every frame.",
                "UI is opaque.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0)));

            l.Add(Mk("taskbar-anim", CatVisual, Risk.Safe,
                "Disable taskbar animations",
                "Turns off taskbar animations and the see-through selection box in folders.",
                "Removes the per-frame animation work from Explorer.",
                "Taskbar changes are instant instead of animated.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv, "TaskbarAnimations", 0),
                RegOp.D("HKCU", PExplorerAdv, "ListviewAlphaSelect", 0),
                RegOp.D("HKCU", PExplorerAdv, "ListviewShadow", 0)));

            l.Add(Mk("menu-delay", CatVisual, Risk.Safe,
                "Menu show delay to zero",
                "Menus open instantly and windows minimise without an animation.",
                "Removes the artificial 400 ms wait before menus open.",
                "Menus appear instantly.",
                false, true,
                RegOp.S("HKCU", PDesktop, "MenuShowDelay", "0"),
                RegOp.S("HKCU", PDesktop, "DragFullWindows", "0"),
                RegOp.S("HKCU", PWindowMetrics, "MinAnimate", "0")));

            l.Add(Mk("aeropeek", CatVisual, Risk.Safe,
                "Disable Aero Peek",
                "Turns off the \"peek at desktop\" preview when you hover the taskbar corner.",
                "Stops the compositor from rendering a live thumbnail of every window on hover.",
                "Taskbar hover shows a label instead of a preview.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\DWM", "EnableAeroPeek", 0),
                RegOp.D("HKCU", PExplorerAdv, "DisallowPeek", 1)));

            l.Add(Mk("background-apps", CatVisual, Risk.Moderate,
                "Disable background apps",
                "Stops Store apps from running in the background when you are not using them.",
                "Stops store apps from running and polling while not in focus.",
                "Store apps stop receiving background updates and notifications until opened.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1),
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0)));
        }

        // ================================================================= BOOT

        private static void BuildBoot(List<Tweak> l)
        {
            l.Add(Mk("fast-startup", CatBoot, Risk.Moderate,
                "Enable Fast Startup",
                "Turns on Fast Startup, so shutting down saves a small snapshot that makes the next boot quicker.",
                "Boot uses a partial hibernation image, cutting cold boot time substantially on SATA systems.",
                "A shutdown is not a true shutdown - the kernel session is reused. If a driver misbehaves, use Restart instead.",
                false, true,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 1)));

            l.Add(Mk("startup-delay", CatBoot, Risk.Safe,
                "Remove startup app delay",
                "Starts your startup apps right away instead of waiting about 10 seconds after sign-in.",
                "Windows deliberately waits 10 seconds before launching startup entries. That wait is pure dead time.",
                "Nothing. Startup apps simply launch sooner.",
                false, true,
                RegOp.D("HKCU", PExplorerSerialize, "StartupDelayInMSec", 0)));

            l.Add(Mk("boot-timeout", CatBoot, Risk.Safe,
                "Boot menu timeout to 3 s",
                "The boot menu waits 3 seconds instead of 30 when you have more than one system. (bcdedit /timeout 3)",
                "The boot manager waits 30 seconds by default when a menu exists.",
                "The boot menu disappears faster. Press F8 earlier if you need it.",
                false, true));

            Tweak bt = l[l.Count - 1];
            bt.ApplyExtra = delegate { Shell.Cmd("bcdedit /timeout 3"); };
            bt.RevertExtra = delegate { Shell.Cmd("bcdedit /timeout 30"); };
            bt.ExtraProbe = delegate
            {
                ShellResult r = Shell.Cmd("bcdedit /enum {bootmgr}");
                return r.StdOut.IndexOf("timeout                3", StringComparison.OrdinalIgnoreCase) >= 0;
            };

            l.Add(Mk("no-boot-gui", CatBoot, Risk.Moderate,
                "Skip the boot logo animation",
                "Boots without the spinning logo animation. (bcdedit bootux disabled)",
                "The animated logo delays the handoff to the session manager.",
                "You see a plain progress bar instead of the logo.",
                false, false));

            Tweak bg = l[l.Count - 1];
            bg.ApplyExtra = delegate { Shell.Cmd("bcdedit /set bootux disabled"); };
            bg.RevertExtra = delegate { Shell.Cmd("bcdedit /set bootux enabled"); };
            bg.ExtraProbe = delegate
            {
                ShellResult r = Shell.Cmd("bcdedit /enum {current}");
                return r.StdOut.IndexOf("bootux                  Disabled", StringComparison.OrdinalIgnoreCase) >= 0;
            };
        }

        // ============================================================== STORAGE

        private static void BuildStorage(List<Tweak> l)
        {
            l.Add(Mk("ntfs-lastaccess", CatStorage, Risk.Safe,
                "Disable last-access timestamps",
                "Stops Windows writing a \"last opened\" time every time a file is read.",
                "Every file read currently writes a timestamp. On an SSD that is a write amplification tax with no benefit.",
                "Backup and sync tools that rely on last-access time behave differently. Last-write time is unaffected.",
                false, true,
                RegOp.D("HKLM", PFileSystem, "NtfsDisableLastAccessUpdate", 1)));

            Tweak la = l[l.Count - 1];
            la.ApplyExtra = delegate { Shell.Cmd("fsutil behavior set disablelastaccess 1"); };
            la.RevertExtra = delegate { Shell.Cmd("fsutil behavior set disablelastaccess 2"); };
            la.ExtraProbe = delegate
            {
                ShellResult r = Shell.Cmd("fsutil behavior query disablelastaccess");
                return r.StdOut.IndexOf("= 1", StringComparison.OrdinalIgnoreCase) >= 0;
            };

            l.Add(Mk("ntfs-8dot3", CatStorage, Risk.Moderate,
                "Disable 8.3 short names",
                "Stops Windows creating an old-style short name (like PROGRA~1) for every new file.",
                "Stops NTFS from generating a second name for every file created.",
                "Very old 16-bit installers that require short paths may fail.",
                false, true,
                RegOp.D("HKLM", PFileSystem, "NtfsDisable8dot3NameCreation", 1)));

            Tweak dot3 = l[l.Count - 1];
            dot3.ApplyExtra = delegate { Shell.Cmd("fsutil behavior set disable8dot3 1"); };
            dot3.RevertExtra = delegate { Shell.Cmd("fsutil behavior set disable8dot3 0"); };
            dot3.ExtraProbe = delegate
            {
                ShellResult r = Shell.Cmd("fsutil behavior query disable8dot3");
                return r.StdOut.IndexOf("= 1", StringComparison.OrdinalIgnoreCase) >= 0;
            };

            l.Add(Mk("trim-ssd", CatStorage, Risk.Safe,
                "Retrim the system drive",
                "Tells your SSD which space is free so it stays fast. (defrag /O /U on the Windows drive)",
                "Restores the free-block map the SSD controller uses. Degraded TRIM shows as write stalls.",
                "Nothing. Safe to run any time.",
                false, true));

            Tweak tr = l[l.Count - 1];
            tr.OneShot = true;
            tr.ApplyExtra = delegate { Shell.Cmd("defrag " + SystemDrive + " /O /U"); };

            l.Add(Mk("sysmain-disk", CatStorage, Risk.Safe,
                "Disable scheduled defrag task",
                "Unregisters the weekly defrag job.",
                "On an SSD the weekly pass is mostly wasted I/O.",
                "You have to retrim by hand (Optimize Drives does it).",
                false, false));

            Tweak sd = l[l.Count - 1];
            sd.ExtraProbe = delegate
            {
                ShellResult r = Shell.Cmd("schtasks /query /tn \"Microsoft\\Windows\\Defrag\\ScheduledDefrag\"");
                return !r.Ok;
            };
            sd.ApplyExtra = delegate
            {
                Shell.Cmd("schtasks /change /tn \"Microsoft\\Windows\\Defrag\\ScheduledDefrag\" /disable");
            };
            sd.RevertExtra = delegate
            {
                Shell.Cmd("schtasks /change /tn \"Microsoft\\Windows\\Defrag\\ScheduledDefrag\" /enable");
            };
        }
    }
}
