using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace VekzyTweaks
{
    /// <summary>
    /// Fourth batch: RAM. What really lowers "In use" in Task Manager is fewer things
    /// running: browsers parking tabs, apps not living in the background, fewer
    /// services, no hypervisor holding memory. That's what this batch goes after.
    /// Plus laptop-only extras and a set of everyday annoyance fixes.
    /// Every entry was checked against a documented policy or command; nothing
    /// here is a placebo registry value.
    /// </summary>
    internal static partial class CatalogVekzy
    {
        private const string PEdgePolicy = @"SOFTWARE\Policies\Microsoft\Edge";
        private const string PChromePolicy = @"SOFTWARE\Policies\Google\Chrome";
        private const string PBravePolicy = @"SOFTWARE\Policies\BraveSoftware\Brave";
        private const string PCdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";

        private static void Batch4(List<Tweak> l)
        {
            Ram4(l);
            RamServices4(l);
            Browser4(l);
            Laptop4(l);
            Everyday4(l);
        }

        // ==================================================================== RAM

        private static void Ram4(List<Tweak> l)
        {
            l.Add(Catalog.Mk("ram-bg-apps-policy", Catalog.CatMemory, Risk.Moderate,
                "Stop every Store app running in the background",
                "LetAppsRunInBackground = Force Deny, by policy for all users.",
                "Store apps (Phone Link, Weather, Mail, Clipchamp...) keep background processes alive after you close them. This is the stronger, machine-wide version of the Background apps switch, and the Windows 11 Settings page can't override it.",
                "Store apps stop getting live tiles, background sync and notifications until you open them. New Teams and WhatsApp (Store versions) only notify while open.",
                false, false,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2)));

            l.Add(Catalog.Mk("ram-phone-link-off", Catalog.CatMemory, Risk.Moderate,
                "Turn off Phone Link",
                "Turns off linking your phone to this PC.",
                "Phone Link keeps a background process and a sync service running from logon, waiting for a phone that most people never connect.",
                "Phone Link stops working: no texts, calls or photos from your phone on the PC.",
                false, false,
                RegOp.D("HKLM", PSystemPolicy, "EnableMmx", 0)));

            l.Add(Catalog.Mk("ram-click-to-do-off", Catalog.CatMemory, Risk.Safe,
                "Turn off Click to Do",
                "Turns off Click to Do, the AI that reads what's on your screen.",
                "Click to Do (Copilot+ PCs) runs an on-screen AI model in the background that analyses what's on your screen.",
                "No Click to Do. On PCs without an NPU this changes nothing.",
                false, true,
                RegOp.D("HKCU", @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo", 1)));

            l.Add(Catalog.Mk("ram-cloud-search-off", Catalog.CatMemory, Risk.Safe,
                "Search stays on this PC",
                "Start search only looks on this PC: no web, OneDrive or Outlook results.",
                "Start search keeps a web-connected search host process warm to fetch OneDrive, Outlook and Bing results as you type. Local-only search is lighter and faster.",
                "Start no longer shows web, OneDrive or Outlook results. Files, apps and settings on this PC still show.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCloudSearch", 0),
                RegOp.D("HKCU", @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1)));

            // ------------------------------------------------ hypervisor (strong)
            Tweak hv = Catalog.Mk("ram-hypervisor-off", Catalog.CatMemory, Risk.Aggressive,
                "Don't start the hypervisor at boot (strong)",
                "Stops the Windows hypervisor starting at boot. (bcdedit hypervisorlaunchtype off)",
                "On most Windows 11 PCs a hypervisor starts at boot for Memory Integrity / VBS, WSL2 and the Android subsystem. It reserves memory and puts a layer under every memory access. Off, that memory comes back and games run a little faster.",
                "WSL2, Docker, Hyper-V, Windows Sandbox and BlueStacks Hyper-V mode stop working. Memory Integrity and VBS go off with it, which lowers security. A few anti-cheats and DRM that need VBS refuse to start. Reboot to take effect; switch off to get it all back.",
                true, false);
            hv.ExtraProbe = delegate { return BcdHas("hypervisorlaunchtype", "Off"); };
            hv.ApplyExtra = delegate
            {
                ShellResult r = Shell.Cmd("bcdedit /set hypervisorlaunchtype off");
                if (!r.Ok) throw new InvalidOperationException("bcdedit refused: " + r.Trimmed);
            };
            hv.RevertExtra = delegate { Shell.Cmd("bcdedit /set hypervisorlaunchtype auto"); };
            l.Add(hv);

            // ------------------------------------------------ standby auto clear
            Tweak sp = Catalog.Mk("ram-standby-autoclear", Catalog.CatMemory, Risk.Moderate,
                "Clean RAM automatically in the background",
                "A background task checks every 5 minutes and clears working sets and the standby list when there's " + StandbyAuto.ThresholdText + ".",
                "Some games stutter when Windows is slow to recycle cached memory for them (the problem ISLC is known for fixing). This keeps a block of truly free RAM ready, without a tool running in the tray.",
                "Doesn't lower \"In use\": standby is cache, not used RAM. Apps and files you reopen load from disk instead of cache, so they open a bit slower. Turn it off to remove the task.",
                false, false);
            sp.ExtraProbe = delegate { return StandbyAuto.Installed(); };
            sp.ApplyExtra = delegate { StandbyAuto.Install(); };
            sp.RevertExtra = delegate { StandbyAuto.Uninstall(); };
            l.Add(sp);
        }

        private static void RamServices4(List<Tweak> l)
        {
            // Safe on any PC: picks.
            Add(l, OptionalService("svc-bcastdvr", Catalog.CatServices, Risk.Safe, "BcastDVRUserService",
                "Disable Game DVR user service", "Stops the per-user Game DVR and broadcast service.", "Xbox Game Bar recording and clips stop working.", true));
            Add(l, OptionalService("svc-diagsvc", Catalog.CatServices, Risk.Safe, "diagsvc",
                "Disable diagnostic execution", "Stops the service that runs Microsoft's diagnostic scripts.", "Get Help troubleshooters can't run their scripts.", true));
            Add(l, OptionalService("svc-winrm", Catalog.CatServices, Risk.Safe, "WinRM",
                "Disable Windows Remote Management", "Stops the remote PowerShell / WinRM listener.", "Nobody can manage this PC with remote PowerShell. Home PCs never use it.", true));
            Add(l, OptionalService("svc-uevagent", Catalog.CatServices, Risk.Safe, "UevAgentService",
                "Disable User Experience Virtualization", "Stops the corporate settings-roaming agent.", "Only matters on company PCs that roam settings with UE-V.", true));
            Add(l, OptionalService("svc-aarsvc", Catalog.CatServices, Risk.Safe, "AarSvc",
                "Disable voice assistant activation", "Stops the Agent Activation Runtime (wake-word listener).", "\"Hey Cortana\" style voice wake-up stops. Typing to Copilot is unaffected.", true));

            // Real trade-offs: there to switch on, not picks.
            Add(l, OptionalService("svc-cdpuser", Catalog.CatServices, Risk.Moderate, "CDPUserSvc",
                "Disable Connected Devices (user)", "Stops the per-user cross-device service.", "Phone Link, Nearby Sharing and clipboard sync between devices stop working.", false));
            Add(l, OptionalService("svc-onesync", Catalog.CatServices, Risk.Moderate, "OneSyncSvc",
                "Disable Sync Host", "Stops mail, calendar and contacts background sync.", "Outlook (new), Mail and Calendar only sync while open.", false));
            Add(l, OptionalService("svc-termservice", Catalog.CatServices, Risk.Moderate, "TermService",
                "Disable Remote Desktop service", "Stops the Remote Desktop host service.", "You can't Remote Desktop into this PC. Connecting out to other PCs still works.", false));
            Add(l, OptionalService("svc-tapisrv", Catalog.CatServices, Risk.Moderate, "TapiSrv",
                "Disable Telephony", "Stops the TAPI telephony service.", "Old dial-up and some VPN clients that use TAPI stop working.", false));
            Add(l, OptionalService("svc-dssvc", Catalog.CatServices, Risk.Moderate, "DsSvc",
                "Disable Data Sharing service", "Stops the data brokering service between apps.", "A few Store apps can't share data with each other.", false));
            Add(l, OptionalService("svc-scdeviceenum", Catalog.CatServices, Risk.Moderate, "ScDeviceEnum",
                "Disable smart card device enumeration", "Stops smart card reader detection.", "Smart cards and some security keys aren't detected.", false));
            Add(l, OptionalService("svc-lanmanserver", Catalog.CatServices, Risk.Aggressive, "LanmanServer",
                "Disable file and printer sharing (server)", "Stops the SMB server so this PC shares nothing on the network.", "Other PCs can't open shared folders or printers on this PC. Opening shares on other PCs still works.", false));
            Add(l, OptionalService("svc-bthserv", Catalog.CatServices, Risk.Aggressive, "bthserv",
                "Disable Bluetooth", "Stops the Bluetooth support service.", "Bluetooth headphones, mice, keyboards and controllers stop working. Only for PCs with no Bluetooth gear.", false));
            Add(l, OptionalService("svc-wbiosrvc", Catalog.CatServices, Risk.Aggressive, "WbioSrvc",
                "Disable Windows biometrics", "Stops the fingerprint and face recognition service.", "Windows Hello fingerprint and face sign-in stop working. Use your PIN or password.", false));
        }

        // ================================================================ browsers

        private static void Browser4(List<Tweak> l)
        {
            l.Add(Catalog.Mk("ram-edge-sleeping-tabs", Catalog.CatMemory, Risk.Safe,
                "Edge: put unused tabs to sleep",
                "Edge puts tabs to sleep after 15 minutes unused, and drops the sidebar and shopping pop-ups.",
                "The browser is the biggest RAM user on most PCs. A sleeping tab gives its memory back and wakes up the moment you click it.",
                "Edge shows \"Your browser is managed by your organization\" because these are policies. A sleeping tab reloads when you click it.",
                false, true,
                RegOp.D("HKLM", PEdgePolicy, "SleepingTabsEnabled", 1),
                RegOp.D("HKLM", PEdgePolicy, "SleepingTabsTimeout", 900),
                RegOp.D("HKLM", PEdgePolicy, "HubsSidebarEnabled", 0),
                RegOp.D("HKLM", PEdgePolicy, "EdgeShoppingAssistantEnabled", 0)));

            l.Add(Catalog.Mk("ram-chrome-memory-saver", Catalog.CatMemory, Risk.Safe,
                "Chrome and Brave: Memory Saver on, no background mode",
                "Chrome and Brave free memory from tabs you aren't using and close fully when you close them.",
                "Memory Saver frees the memory of tabs you haven't looked at in a while. Background mode keeps Chrome running with all its extensions after you close the last window.",
                "The browser shows \"Managed by your organization\". Inactive tabs reload when you click them. Chrome apps and extensions don't run while the browser is closed.",
                false, true,
                RegOp.D("HKLM", PChromePolicy, "HighEfficiencyModeEnabled", 1),
                RegOp.D("HKLM", PChromePolicy, "BackgroundModeEnabled", 0),
                RegOp.D("HKLM", PBravePolicy, "HighEfficiencyModeEnabled", 1),
                RegOp.D("HKLM", PBravePolicy, "BackgroundModeEnabled", 0)));
        }

        // ================================================================= laptops

        private static void Laptop4(List<Tweak> l)
        {
            if (Catalog.HasBattery)
            {
                // Battery saver at 30 % instead of 20 %. Only the battery side changes.
                Tweak bs = Catalog.Mk("laptop-battery-saver-30", Catalog.CatPower, Risk.Safe,
                    "Battery saver kicks in at 30%",
                    "Turns battery saver on automatically at 30% instead of 20%. Battery side only.",
                    "Battery saver stops background apps and syncing and dims the screen. Starting it earlier gives you noticeably more time on the last third of the battery.",
                    "Below 30% on battery, background sync pauses and the screen dims slightly.",
                    false, true);
                const string key = "pwr2:laptop-battery-saver-30";
                bs.ExtraProbe = delegate
                {
                    int[] v = Catalog.PowerIndexes("SUB_ENERGYSAVER", "ESBATTTHRESHOLD");
                    return v != null && v[1] == 30;
                };
                bs.ApplyExtra = delegate
                {
                    int[] v = Catalog.PowerIndexes("SUB_ENERGYSAVER", "ESBATTTHRESHOLD");
                    if (v != null) RememberOnce(key, v[1].ToString());
                    Shell.PowerCfg("/setdcvalueindex SCHEME_CURRENT SUB_ENERGYSAVER ESBATTTHRESHOLD 30");
                    Shell.PowerCfg("/setactive SCHEME_CURRENT");
                };
                bs.RevertExtra = delegate
                {
                    string prior = State.Get(key, "");
                    if (prior == "") return;
                    Shell.PowerCfg("/setdcvalueindex SCHEME_CURRENT SUB_ENERGYSAVER ESBATTTHRESHOLD " + prior);
                    Shell.PowerCfg("/setactive SCHEME_CURRENT");
                    State.Remove(key);
                    State.Save();
                };
                l.Add(bs);
            }
            else
            {
                // Desktops only: a laptop needs the full file to hibernate on a flat battery.
                Tweak hr = Catalog.Mk("hiberfile-reduced", Catalog.CatPower, Risk.Safe,
                    "Smaller hibernation file, keep Fast Startup",
                    "Shrinks the hibernation file to about 20% of your RAM. (powercfg /h /type reduced)",
                    "The full hibernation file is ~40% of your RAM on disk. The reduced one is half that and still gives you Fast Startup's quicker boot. The middle ground between hibernation on and off.",
                    "Full hibernate (the Hibernate menu item) isn't available. Sleep and Fast Startup work.",
                    false, false);
                hr.ExtraProbe = delegate { return State.GetBool("tweak:hiberfile-reduced", false); };
                hr.ApplyExtra = delegate
                {
                    ShellResult r = Shell.PowerCfg("/h /type reduced");
                    if (!r.Ok) throw new InvalidOperationException("powercfg refused: " + r.Trimmed);
                };
                hr.RevertExtra = delegate { Shell.PowerCfg("/h /type full"); };
                l.Add(hr);
            }
        }

        // ================================================================ everyday

        private static void Everyday4(List<Tweak> l)
        {
            l.Add(Catalog.Mk("settings-suggestions-off", Catalog.CatPrivacy, Risk.Safe,
                "No suggested content in Settings",
                "Turns off the suggestions and promos at the top of the Settings app.",
                "Settings loads promo tiles (Microsoft 365, Game Pass, OneDrive) from the web every time it opens.",
                "Nothing user-facing beyond the promos going away.",
                false, true,
                RegOp.D("HKCU", PCdm, "SubscribedContent-338393Enabled", 0)));

            l.Add(Catalog.Mk("welcome-experience-off", Catalog.CatPrivacy, Risk.Safe,
                "No \"welcome\" screen after updates",
                "Turns off the Windows welcome experience (SubscribedContent-310093).",
                "After big updates Windows shows a full-screen \"see what's new\" page before your desktop.",
                "Nothing user-facing.",
                false, true,
                RegOp.D("HKCU", PCdm, "SubscribedContent-310093Enabled", 0)));

            l.Add(Catalog.Mk("explorer-full-path", Catalog.CatExplorer, Risk.Safe,
                "Show the full path in File Explorer",
                "File Explorer shows the full folder path at the top.",
                "You always see exactly which folder you're in, not just its name.",
                "Nothing.",
                false, false,
                RegOp.D("HKCU", PExplorer + @"\CabinetState", "FullPath", 1)));
        }
    }

    /// <summary>
    /// The automatic standby clear: a SYSTEM scheduled task that runs a copy of
    /// VekzyTweaks with --purge-standby every 5 minutes. The copy lives in the
    /// app's ProgramData folder so moving or deleting the downloaded exe doesn't
    /// break the task.
    /// </summary>
    public static class StandbyAuto
    {
        private const string TaskName = @"VekzyTweaks\StandbyClear";

        public static string ThresholdText { get { return "less than 1 GB free (10% of RAM on small PCs) or over 90% in use"; } }

        private static string ExePath
        {
            get { return Path.Combine(Logger.Dir, "VekzyTweaks-standby.exe"); }
        }

        public static bool Installed()
        {
            return Shell.Run("schtasks.exe", "/Query /TN \"" + TaskName + "\"", 15000).Ok;
        }

        public static void Install()
        {
            string me = System.Reflection.Assembly.GetEntryAssembly().Location;
            Directory.CreateDirectory(Logger.Dir);
            File.Copy(me, ExePath, true);
            ShellResult r = Shell.Run("schtasks.exe",
                "/Create /F /TN \"" + TaskName + "\" /SC MINUTE /MO 5 /RU SYSTEM /RL HIGHEST /TR \"\\\"" + ExePath + "\\\" --purge-standby\"", 15000);
            if (!r.Ok) throw new InvalidOperationException("could not create the scheduled task: " + r.Trimmed);
        }

        public static void Uninstall()
        {
            Shell.Run("schtasks.exe", "/Delete /F /TN \"" + TaskName + "\"", 15000);
            try { if (File.Exists(ExePath)) File.Delete(ExePath); } catch { }
        }

        /// <summary>What the task runs. Clears standby only when free memory is low.</summary>
        public static void RunOnce()
        {
            Memory.Snapshot m = Memory.Read();
            ulong limit = Math.Min(1024UL * 1024 * 1024, m.TotalPhysBytes / 10);
            if (limit == 0) return;

            ulong free = 0;
            try
            {
                // Free + zeroed pages: memory that's truly unused, not cache.
                using (PerformanceCounter c = new PerformanceCounter("Memory", "Free & Zero Page List Bytes", true))
                    free = (ulong)c.NextValue();
            }
            catch
            {
                // Counter unavailable (rare, broken perf counters): fall back to
                // "available", which includes standby, so this rarely fires.
                free = m.AvailPhysBytes;
            }
            // Same trigger idea as Windows Memory Cleaner's auto mode: clean when
            // truly free memory runs low or overall use goes past 90%.
            if (free < limit || m.LoadPercent >= 90) Cleaner.Quick();
        }
    }
}
