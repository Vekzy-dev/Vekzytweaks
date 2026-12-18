using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace VekzyTweaks
{
    /// <summary>
    /// The VekzyTweaks additions. Same rules as the rest of the catalog: every entry
    /// says what it writes, why that helps, and what you give up. Anything that
    /// isn't a plain registry value remembers the old value itself so the switch
    /// can put it back.
    ///
    /// A few popular "tweaks" are left out on purpose because they don't do
    /// anything on a modern build. The README has that list and the reasons.
    /// </summary>
    internal static partial class CatalogVekzy
    {
        private const string PServices = @"SYSTEM\CurrentControlSet\Services";
        private const string PControl = @"SYSTEM\CurrentControlSet\Control";
        private const string PExplorerAdv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string PExplorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer";
        private const string PWU = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        private const string PSystemPolicy = @"SOFTWARE\Policies\Microsoft\Windows\System";
        private const string PExplorerPolicy = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";

        // powercfg setting GUIDs, written out because some of the aliases are
        // missing on older builds.
        internal const string SubPci = "501a4d13-42af-4429-9fd1-a8218c268e20";
        internal const string Aspm = "ee12f906-d277-404b-b6da-e5fa1a576df5";
        internal const string SubDisk = "0012ee47-9041-4b5d-9b77-535fba8b1442";
        internal const string DiskIdle = "6738e2c4-e8a5-4a42-b16a-e040e769756e";
        private const string SubCpu = "54533251-82be-4824-96c1-47b60b740d00";
        private const string Epp = "36687f9e-e3a5-4dbf-b1dc-15eb381c6863";
        private const string IdleDisable = "5d76a2ca-e8c0-402f-a133-2158492d58ad";

        /// <summary>Ids added by this file, so the app can mark them as new.</summary>
        public static readonly HashSet<string> Ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void Build(List<Tweak> l)
        {
            int first = l.Count;
            BuildAll(l);
            for (int i = first; i < l.Count; i++) Ids.Add(l[i].Id);
        }

        private static void BuildAll(List<Tweak> l)
        {
            Gaming(l);
            Network(l);
            Power(l);
            MemoryTweaks(l);
            Privacy(l);
            Explorer(l);
            Boot(l);
            StorageTweaks(l);
            Updates(l);
            Extreme(l);
            Services(l);
            Batch2(l);
            Batch3(l);
        }

        // ================================================================ GAMING

        private static void Gaming(List<Tweak> l)
        {
            Tweak swap = Catalog.Mk("windowed-flip", Catalog.CatGaming, Risk.Safe,
                "Optimizations for windowed games",
                "Turns on SwapEffectUpgradeEnable in the DirectX user settings.",
                "Old DX10/11 games in windowed or borderless mode get moved to the flip presentation model. That cuts a frame of latency and lets VRR and Auto HDR work in a window.",
                "Nothing. A handful of very old DX9 titles ignore it.",
                false, true);
            const string dxPath = @"Software\Microsoft\DirectX\UserGpuPreferences";
            swap.ExtraProbe = delegate
            {
                return Reg.GetString("HKCU", dxPath, "DirectXUserGlobalSettings", "")
                          .IndexOf("SwapEffectUpgradeEnable=1", StringComparison.OrdinalIgnoreCase) >= 0;
            };
            swap.ApplyExtra = delegate
            {
                // This one string holds several settings, so merge into it rather
                // than stomping whatever the Settings app already put there.
                string cur = Reg.GetString("HKCU", dxPath, "DirectXUserGlobalSettings", "");
                RememberOnce("dx.global", Reg.Snapshot("HKCU", dxPath, "DirectXUserGlobalSettings"));
                Reg.SetString("HKCU", dxPath, "DirectXUserGlobalSettings", SetPair(cur, "SwapEffectUpgradeEnable", "1"));
            };
            swap.RevertExtra = delegate { RestoreRemembered("dx.global", "HKCU", dxPath, "DirectXUserGlobalSettings"); };
            l.Add(swap);

            l.Add(Catalog.Mk("mpo-off", Catalog.CatGaming, Risk.Moderate,
                "Disable Multiplane Overlay (MPO)",
                "Turns off Multiplane Overlay, a display feature behind a lot of flicker and stutter on multi-monitor setups.",
                "MPO is behind a lot of the black-flicker and stutter reports on multi-monitor setups, especially with a high refresh screen next to a 60 Hz one. Only turn it on if you actually see that.",
                "A little more GPU work for video playback. Recent 24H2 builds can ignore the value.",
                true, false,
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5)));

            l.Add(Catalog.Mk("sticky-keys-off", Catalog.CatGaming, Risk.Safe,
                "No Sticky Keys pop-up when you spam Shift",
                "Clears the hotkey bits on Sticky Keys, Toggle Keys and Filter Keys.",
                "Pressing Shift five times mid-game alt-tabs you out to a dialog. This stops the shortcut, the features still work if you turn them on in Settings.",
                "The five-times-Shift shortcut stops opening Sticky Keys.",
                false, true,
                RegOp.S("HKCU", @"Control Panel\Accessibility\StickyKeys", "Flags", "506"),
                RegOp.S("HKCU", @"Control Panel\Accessibility\ToggleKeys", "Flags", "58"),
                RegOp.S("HKCU", @"Control Panel\Accessibility\Keyboard Response", "Flags", "122")));

            l.Add(Catalog.Mk("ink-workspace-off", Catalog.CatGaming, Risk.Safe,
                "Disable Windows Ink Workspace",
                "Turns off the Windows Ink pen panel.",
                "Drawing tablets (osu!, art apps) otherwise get the Ink overlay and pen flicks layered on top of the driver.",
                "The Ink Workspace panel is gone. Pen input itself still works.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\WindowsInkWorkspace", "AllowWindowsInkWorkspace", 0)));
        }

        // ================================================================ NETWORK

        private static void Network(List<Tweak> l)
        {
            const string dns = @"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters";
            l.Add(Catalog.Mk("dns-negative-cache", Catalog.CatNetwork, Risk.Safe,
                "Don't cache failed DNS lookups",
                "Windows stops remembering \"that website doesn't exist\" after one failed lookup.",
                "When a lookup fails once (router hiccup, VPN switching) Windows keeps answering \"not found\" for several minutes. This makes it ask again straight away.",
                "Nothing user-facing.",
                false, true,
                RegOp.D("HKLM", dns, "MaxNegativeCacheTtl", 0)));

            l.Add(Catalog.Mk("smb-throttle-off", Catalog.CatNetwork, Risk.Safe,
                "Remove SMB bandwidth throttling",
                "Stops Windows slowing down copies to and from network folders.",
                "Windows slows file copies to network shares when it thinks the link is high latency. On Wi-Fi it guesses wrong a lot.",
                "Nothing user-facing.",
                false, true,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "DisableBandwidthThrottling", 1)));

            l.Add(NicProperty("nic-eee-off", Risk.Safe, true,
                "Disable Energy Efficient Ethernet",
                "Turns off Energy Efficient Ethernet on every network card that has it.",
                "EEE drops the link into low-power between packets. Waking it back up adds latency right when a game packet arrives.",
                "Slightly higher idle power on the network card.",
                "*EEE", "0"));

            l.Add(NicProperty("nic-interrupt-mod-off", Risk.Aggressive, false,
                "Disable interrupt moderation",
                "Network cards hand each packet over the moment it arrives instead of in batches.",
                "The NIC normally waits and batches packets into one interrupt. Turning that off delivers each packet the moment it lands.",
                "More CPU time spent on networking, noticeable during big downloads. Worth it only for competitive play.",
                "*InterruptModeration", "0"));

            l.Add(NicProperty("nic-flow-control-off", Risk.Moderate, false,
                "Disable Ethernet flow control",
                "Network cards ignore \"please pause\" signals from the router or switch.",
                "Pause frames from a congested switch stall the whole link for a moment. Without them, TCP handles congestion on its own.",
                "On a cheap, overloaded switch you might see more retransmits.",
                "*FlowControl", "0"));

            l.Add(NicProperty("nic-lso-off", Risk.Moderate, false,
                "Disable Large Send Offload",
                "The CPU splits up big uploads itself instead of the network card doing it.",
                "LSO lets the card chop up big sends, but some drivers hold packets to do it, which shows up as latency spikes in games and calls.",
                "A bit more CPU during large uploads.",
                "*LsoV2IPv4|*LsoV2IPv6", "0"));

            l.Add(Catalog.Mk("wifi-sense-off", Catalog.CatNetwork, Risk.Safe,
                "Don't auto-join suggested hotspots",
                "Windows stops connecting by itself to open hotspots it suggests.",
                "Stops Windows from joining open \"suggested\" hotspots in the background, which drops your real connection for a few seconds.",
                "Nothing user-facing.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\WcmSvc\wifinetworkmanager\config", "AutoConnectAllowedOEM", 0)));
        }

        // ================================================================ POWER

        private static void Power(List<Tweak> l)
        {
            l.Add(PowerSetting("pcie-aspm-off", Catalog.CatPower, Risk.Safe, true,
                "PCIe link power saving off (plugged in)",
                "Sets PCI Express Link State Power Management to Off on AC.",
                "ASPM lets the GPU and NVMe links nap between transfers. Waking the link costs microseconds, which you can see as frame-time spikes. Battery settings are left alone.",
                "A couple of watts more at idle when plugged in.",
                SubPci, Aspm, 0));

            l.Add(PowerSetting("disk-idle-off", Catalog.CatPower, Risk.Safe, true,
                "Never spin down disks (plugged in)",
                "Turn off hard disk after = never, on AC.",
                "A spun-down drive takes seconds to come back. That's the freeze when you open a folder on a second drive.",
                "Hard drives use a few watts more while idle.",
                SubDisk, DiskIdle, 0));

            l.Add(PowerSetting("epp-performance", Catalog.CatPower, Risk.Moderate, false,
                "Energy preference to full performance",
                "Tells the CPU to always choose speed over saving power when plugged in.",
                "Tells the CPU's own boost logic to prefer speed over efficiency. Ultimate Performance already does this, this covers you if you stay on Balanced.",
                "Higher idle temps and fan noise.",
                SubCpu, Epp, 0));
        }

        // ================================================================ MEMORY

        private static void MemoryTweaks(List<Tweak> l)
        {
            double gb = 0;
            try { gb = Memory.Read().InstalledGb; } catch { }

            l.Add(MmAgent("mmagent-prelaunch-off", Risk.Safe, false,
                "Disable app pre-launch",
                "Stops Windows starting Store apps in the background before you open them. (Disable-MMAgent)",
                "Windows guesses which Store apps you'll open and starts them in the background ahead of time. That's RAM and disk you didn't ask to spend.",
                "Store apps you open a lot launch a moment slower.",
                "ApplicationPreLaunch"));

            l.Add(MmAgent("mmagent-compression-off", Risk.Moderate, false,
                "Disable memory compression",
                "Stops Windows compressing memory pages. (Disable-MMAgent)",
                "Compression trades CPU time for RAM. With 16 GB or more you have the RAM, so the CPU work is wasted, and decompressing a page shows up as a hitch.",
                "Task Manager's \"In use\" goes UP, not down: pages that used to be stored compressed now take their full size. On 8 GB machines you'll page to disk sooner. Only for 16 GB and up, and only if you see hitches.",
                "MemoryCompression"));

            l.Add(MmAgent("mmagent-pagecombine-off", Risk.Safe, false,
                "Disable page combining",
                "Stops Windows scanning memory for identical pages to merge. (Disable-MMAgent)",
                "Windows periodically scans RAM for identical pages to merge. That scan is CPU work you don't need with plenty of memory.",
                "Slightly higher RAM use.",
                "PageCombining"));

            int kb = (int)Math.Min(int.MaxValue, Math.Max(0, gb * 1024 * 1024));
            if (kb > 0)
            {
                l.Add(Catalog.Mk("svchost-split", Catalog.CatMemory, Risk.Moderate,
                    "Group services into fewer svchost processes",
                    "SvcHostSplitThresholdInKB = your installed RAM (" + Math.Round(gb) + " GB).",
                    "Above 3.5 GB of RAM Windows gives almost every service its own svchost.exe. Raising the threshold groups them again: 70-ish fewer processes, less memory overhead.",
                    "If one grouped service crashes it takes its neighbours down with it. Task Manager shows fewer, bigger svchosts.",
                    true, false,
                    RegOp.D("HKLM", PControl, "SvcHostSplitThresholdInKB", kb)));
            }
        }

        // ================================================================ PRIVACY

        private static void Privacy(List<Tweak> l)
        {
            l.Add(Catalog.Mk("feedback-prompts-off", Catalog.CatPrivacy, Risk.Safe,
                "Never ask for feedback",
                "Sets the Feedback Hub prompt frequency to never.",
                "No \"How likely are you to recommend Windows?\" pop-ups.",
                "Nothing user-facing.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1)));

            l.Add(Catalog.Mk("inking-typing-off", Catalog.CatPrivacy, Risk.Safe,
                "Stop collecting typing and inking data",
                "Stops Windows learning from what you type and write, and from your contacts.",
                "Windows builds a personal dictionary from what you type and write and syncs it. That's a background indexer you don't need.",
                "Handwriting recognition stops learning your writing.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1),
                RegOp.D("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1),
                RegOp.D("HKCU", @"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0),
                RegOp.D("HKCU", @"Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 0)));

            l.Add(Catalog.Mk("app-tracking-off", Catalog.CatPrivacy, Risk.Safe,
                "Stop tracking which apps you launch",
                "Start stops keeping track of which apps you open most.",
                "Every launch gets logged for the Start menu's \"most used\" list.",
                "Start no longer shows a most-used list.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv, "Start_TrackProgs", 0)));

            l.Add(Catalog.Mk("ceip-off", Catalog.CatPrivacy, Risk.Safe,
                "Leave the Customer Experience program",
                "Leaves Microsoft's Customer Experience Improvement Program.",
                "Stops the SQM usage uploader that runs on a schedule.",
                "Nothing user-facing.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\SQMClient\Windows", "CEIPEnable", 0)));

            l.Add(Catalog.Mk("appcompat-telemetry-off", Catalog.CatPrivacy, Risk.Safe,
                "Disable app compatibility telemetry",
                "Stops Windows collecting and sending a list of the apps you have installed.",
                "The inventory collector scans every installed program and is one of the usual causes of the random CompatTelRunner CPU spike.",
                "Nothing user-facing.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "AITEnable", 0),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableInventory", 1),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableUAR", 1)));

            l.Add(ScheduledTasks("telemetry-tasks-off", Catalog.CatPrivacy, Risk.Safe, true,
                "Disable telemetry scheduled tasks",
                "Turns off the compatibility appraiser, CEIP, disk diagnostic and feedback tasks.",
                "These are the jobs that wake up while you're gaming and pin a core for a minute. Disabling the tasks stops them at the source.",
                "Nothing user-facing.",
                @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
                @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
                @"\Microsoft\Windows\Application Experience\StartupAppTask",
                @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
                @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
                @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector",
                @"\Microsoft\Windows\Feedback\Siuf\DmClient",
                @"\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload",
                @"\Microsoft\Windows\Autochk\Proxy"));

            l.Add(Catalog.Mk("speech-online-off", Catalog.CatPrivacy, Risk.Safe,
                "Disable online speech recognition",
                "Voice typing and speech recognition stop sending your voice to Microsoft.",
                "Stops voice snippets going to the cloud service.",
                "Voice typing (Win+H) and dictation in some apps stop working.",
                false, false,
                RegOp.D("HKCU", @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0)));

            l.Add(Catalog.Mk("language-list-off", Catalog.CatPrivacy, Risk.Safe,
                "Don't share your language list with websites",
                "Websites can't see the list of languages set up on your PC.",
                "One less fingerprinting signal for every site you visit.",
                "Some sites pick their language from your IP instead.",
                false, true,
                RegOp.D("HKCU", @"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1)));

            l.Add(Catalog.Mk("wer-policy-off", Catalog.CatPrivacy, Risk.Moderate,
                "Disable Windows Error Reporting",
                "Windows stops creating and sending crash reports.",
                "When something crashes, WER collects a dump and queues an upload. That's disk and CPU right after a crash, when you want the machine back.",
                "No crash dumps get sent, so Microsoft can't match your crash to a fix.",
                false, false,
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1)));

            l.Add(Catalog.Mk("cloud-clipboard-off", Catalog.CatPrivacy, Risk.Moderate,
                "Disable cloud clipboard sync",
                "Your clipboard stops syncing to your other devices.",
                "Stops your clipboard being uploaded so it can sync to other devices.",
                "Clipboard sync between your PCs/phone stops. Local Win+V history still works.",
                false, false,
                RegOp.D("HKLM", PSystemPolicy, "AllowCrossDeviceClipboard", 0)));

            l.Add(Catalog.Mk("location-off", Catalog.CatPrivacy, Risk.Moderate,
                "Turn off location access",
                "Sets the location consent store to Deny.",
                "No app can ask where you are, and the location platform stops polling.",
                "Weather, Maps and Find My Device can't find you. Time zone auto-detect stops.",
                false, false,
                RegOp.S("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Deny")));

            l.Add(Catalog.Mk("edge-telemetry-off", Catalog.CatPrivacy, Risk.Safe,
                "Turn off Edge usage reporting",
                "Edge stops sending usage data and browsing info to Microsoft.",
                "Even if you don't use Edge, it runs background updaters that report usage.",
                "Edge shows \"Your browser is managed by your organization\".",
                false, false,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "MetricsReportingEnabled", 0),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "PersonalizationReportingEnabled", 0),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "DiagnosticData", 0)));
        }

        // ================================================================ EXPLORER

        private static void Explorer(List<Tweak> l)
        {
            const string clsid = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
            Tweak menu = Catalog.Mk("classic-context-menu", Catalog.CatExplorer, Risk.Safe,
                "Classic right-click menu (Windows 11)",
                "Registers an empty handler for the new context menu so Explorer falls back to the full one.",
                "No more \"Show more options\". The old menu opens instantly; the new one loads its handlers lazily and you usually need the second click anyway.",
                "You lose the new compact menu. Takes effect after Explorer restarts.",
                false, true);
            menu.ExtraProbe = delegate { return KeyExists("HKCU", clsid + @"\InprocServer32"); };
            menu.ApplyExtra = delegate
            {
                RememberOnce("ctx.existed", KeyExists("HKCU", clsid) ? "1" : "0");
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(clsid + @"\InprocServer32"))
                    k.SetValue("", "", RegistryValueKind.String);
            };
            menu.RevertExtra = delegate
            {
                // Only remove the key if we were the ones who made it.
                if (State.Get("ctx.existed", "0") == "0")
                    try { Registry.CurrentUser.DeleteSubKeyTree(clsid, false); } catch { }
                else
                    try { Registry.CurrentUser.DeleteSubKeyTree(clsid + @"\InprocServer32", false); } catch { }
                State.Remove("ctx.existed");
            };
            l.Add(menu);

            l.Add(Catalog.Mk("taskbar-end-task", Catalog.CatExplorer, Risk.Safe,
                "\"End task\" on taskbar right-click",
                "Adds \"End task\" when you right-click an app on the taskbar (Windows 11 23H2 and later).",
                "Right-click a frozen game on the taskbar and kill it, no Task Manager needed.",
                "Nothing. Older builds ignore it.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1)));

            l.Add(Catalog.Mk("hover-fast", Catalog.CatExplorer, Risk.Safe,
                "Faster hover previews",
                "Tooltips and previews show up almost instantly when you hover.",
                "Taskbar thumbnails and tooltips show up as soon as you point at them.",
                "Tooltips can pop up when you're just passing over something.",
                false, true,
                RegOp.S("HKCU", @"Control Panel\Mouse", "MouseHoverTime", "10")));

            l.Add(Catalog.Mk("quick-access-quiet", Catalog.CatExplorer, Risk.Safe,
                "Stop Quick Access listing recent files",
                "Quick Access stops showing your recent files and folders.",
                "Opening Explorer no longer waits on a recent-files scan, which is slow when something in the list is on a sleeping drive or a network share.",
                "Quick Access only shows pinned folders.",
                false, true,
                RegOp.D("HKCU", PExplorer, "ShowRecent", 0),
                RegOp.D("HKCU", PExplorer, "ShowFrequent", 0)));

            l.Add(Catalog.Mk("open-to-this-pc", Catalog.CatExplorer, Risk.Safe,
                "Open Explorer to This PC",
                "File Explorer opens on This PC instead of Home.",
                "Skips building the Home view. Small thing, but you see your drives straight away.",
                "Nothing.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "LaunchTo", 1)));

            l.Add(Catalog.Mk("show-extensions", Catalog.CatExplorer, Risk.Safe,
                "Show file extensions",
                "Shows the end of file names, like .exe or .pdf, so you can see what a file really is.",
                "Not a speed thing, but you'll spot \"invoice.pdf.exe\" for what it is.",
                "Nothing.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "HideFileExt", 0)));

            l.Add(Catalog.Mk("no-shortcut-suffix", Catalog.CatExplorer, Risk.Safe,
                "No \" - Shortcut\" on new shortcuts",
                "ShortcutNameTemplate=\"%s.lnk\".",
                "Quality of life.",
                "Nothing.",
                false, false,
                RegOp.S("HKCU", PExplorer + @"\NamingTemplates", "ShortcutNameTemplate", "%s.lnk")));

            l.Add(Catalog.Mk("lockscreen-blur-off", Catalog.CatExplorer, Risk.Safe,
                "No blur on the sign-in screen",
                "The sign-in screen shows your wallpaper sharp, without the blur.",
                "The sign-in screen renders without the acrylic blur pass, which you notice on weak iGPUs.",
                "The sign-in background is sharp instead of blurred.",
                false, true,
                RegOp.D("HKLM", PSystemPolicy, "DisableAcrylicBackgroundOnLogon", 1)));

            l.Add(Catalog.Mk("news-feed-off", Catalog.CatExplorer, Risk.Safe,
                "Remove News and Interests (Windows 10)",
                "Removes the weather and news button from the Windows 10 taskbar.",
                "The weather widget on the Windows 10 taskbar is an Edge WebView that stays resident and refreshes all day.",
                "No weather/news on the taskbar.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0),
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Feeds", "ShellFeedsTaskbarViewMode", 2)));

            l.Add(Catalog.Mk("meet-now-off", Catalog.CatExplorer, Risk.Safe,
                "Remove Meet Now (Windows 10)",
                "Removes the Meet Now camera button from the Windows 10 taskbar.",
                "One less tray icon and the Skype hook behind it.",
                "Nothing.",
                false, true,
                RegOp.D("HKLM", PExplorerPolicy, "HideSCAMeetNow", 1)));
        }

        // ================================================================ BOOT

        private static void Boot(List<Tweak> l)
        {
            l.Add(Catalog.Mk("shutdown-waits", Catalog.CatBoot, Risk.Safe,
                "Shorter shutdown waits",
                "Windows waits 3-5 seconds, not 20, for stuck apps and services when you shut down.",
                "By default Windows waits up to 20 seconds for each stuck app or service at shutdown. Healthy ones finish in well under a second, so this only trims the hangs.",
                "A service that genuinely needs longer than 3 s to save state gets cut off.",
                false, true,
                RegOp.S("HKLM", PControl, "WaitToKillServiceTimeout", "3000"),
                RegOp.S("HKCU", @"Control Panel\Desktop", "HungAppTimeout", "3000"),
                RegOp.S("HKCU", @"Control Panel\Desktop", "WaitToKillAppTimeout", "5000")));

            l.Add(Catalog.Mk("auto-end-tasks", Catalog.CatBoot, Risk.Moderate,
                "Close hung apps at shutdown without asking",
                "Stuck apps get closed at shutdown instead of Windows asking you about them.",
                "No more \"This app is preventing shutdown\" screen.",
                "An app with unsaved work gets closed instead of asking you. Save first.",
                false, false,
                RegOp.S("HKCU", @"Control Panel\Desktop", "AutoEndTasks", "1")));

            l.Add(Catalog.Mk("lock-screen-off", Catalog.CatBoot, Risk.Safe,
                "Skip the lock screen",
                "Goes straight to the password or PIN box, without the lock screen picture first.",
                "Boot goes straight to the password box instead of the picture you have to swipe away first.",
                "No Spotlight image or widgets on the lock screen.",
                false, false,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Personalization", "NoLockScreen", 1)));

            l.Add(Catalog.Mk("verbose-status", Catalog.CatBoot, Risk.Safe,
                "Show what Windows is doing at boot and shutdown",
                "Boot and shutdown show what Windows is doing instead of just \"Please wait\".",
                "Instead of \"Please wait\" you see which service is holding things up, so you know what to disable.",
                "More text on the boot screen.",
                false, false,
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "VerboseStatus", 1)));
        }

        // ================================================================ STORAGE

        private static void StorageTweaks(List<Tweak> l)
        {
            l.Add(Catalog.Mk("storage-sense-on", Catalog.CatStorage, Risk.Safe,
                "Turn on Storage Sense",
                "Turns on Storage Sense, which cleans up temp files by itself when space runs low.",
                "Windows clears temp files and old update leftovers by itself when the disk gets low, so you don't have to remember.",
                "Nothing. Downloads and the Recycle Bin are only touched if you change that in Settings.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", 1)));

            l.Add(Catalog.Mk("ntfs-memory", Catalog.CatStorage, Risk.Moderate,
                "Give NTFS more cache memory",
                "Gives the file system a bigger memory cache for folder and file info.",
                "NTFS gets a bigger paged pool for its metadata cache. Helps when you work with huge folders: game installs, node_modules, photo libraries.",
                "Uses more kernel memory. Not worth it under 16 GB.",
                true, false,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsMemoryUsage", 2)));

            Tweak thumbs = Catalog.Mk("deb-thumbcache", Catalog.CatDebloat, Risk.Safe,
                "Clear the thumbnail cache",
                "Deletes thumbcache_*.db and iconcache_*.db.",
                "The cache can grow past a gigabyte and a corrupt one makes Explorer slow or shows wrong thumbnails.",
                "Thumbnails rebuild the next time you open each folder. Files Explorer has open are skipped.",
                false, false);
            thumbs.OneShot = true;
            thumbs.ApplyExtra = delegate
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer");
                long freed = DeleteFiles(dir, "thumbcache_*.db") + DeleteFiles(dir, "iconcache_*.db");
                Logger.Ok("thumbnail cache cleared, " + freed / 1048576 + " MB");
            };
            l.Add(thumbs);

            Tweak shaders = Catalog.Mk("deb-shadercache", Catalog.CatDebloat, Risk.Safe,
                "Clear the GPU shader caches",
                "Empties D3DSCache plus the NVIDIA and AMD DirectX/OpenGL caches.",
                "Worth doing after a driver update. Stale shaders from the old driver cause stutter and the occasional crash.",
                "The first launch of each game stutters for a minute while it rebuilds shaders.",
                false, false);
            shaders.OneShot = true;
            shaders.ApplyExtra = delegate
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string localLow = Path.Combine(Path.GetDirectoryName(local), "LocalLow");
                string[] dirs = new string[]
                {
                    Path.Combine(local, "D3DSCache"),
                    Path.Combine(local, @"NVIDIA\DXCache"),
                    Path.Combine(local, @"NVIDIA\GLCache"),
                    Path.Combine(localLow, @"NVIDIA\PerDriverVersion\DXCache"),
                    Path.Combine(local, @"AMD\DxCache"),
                    Path.Combine(local, @"AMD\DxcCache"),
                    Path.Combine(local, @"AMD\GLCache"),
                    Path.Combine(local, @"AMD\VkCache")
                };
                long freed = 0;
                for (int i = 0; i < dirs.Length; i++) freed += EmptyDirectory(dirs[i]);
                Logger.Ok("shader caches cleared, " + freed / 1048576 + " MB");
            };
            l.Add(shaders);

            Tweak doCache = Catalog.Mk("deb-do-cache", Catalog.CatDebloat, Risk.Safe,
                "Clear the Delivery Optimization cache",
                "Deletes update files Windows kept to share with other PCs.",
                "Update pieces Windows kept around to share with other PCs. Often several GB.",
                "Nothing. Windows downloads them again if it needs them.",
                false, true);
            doCache.OneShot = true;
            doCache.ApplyExtra = delegate { Shell.Ps("Delete-DeliveryOptimizationCache -Force -ErrorAction SilentlyContinue"); };
            l.Add(doCache);

            Tweak bin = Catalog.Mk("deb-recycle-bin", Catalog.CatDebloat, Risk.Moderate,
                "Empty the Recycle Bin",
                "Empties the Recycle Bin on every drive.",
                "Deleted files still take up space until the bin is emptied.",
                "Anything in the bin is gone for good. Irreversible.",
                false, false);
            bin.OneShot = true;
            bin.ApplyExtra = delegate { Shell.Ps("Clear-RecycleBin -Force -ErrorAction SilentlyContinue"); };
            l.Add(bin);
        }

        // ================================================================ UPDATES

        private static void Updates(List<Tweak> l)
        {
            l.Add(Catalog.Mk("upd-defer", Catalog.CatUpdates, Risk.Safe,
                "Delay updates instead of blocking them",
                "Feature updates deferred 365 days, quality updates 7 days.",
                "The sane middle ground. You still get security fixes, just a week after everyone else has found the broken ones, and big feature updates stop showing up unannounced.",
                "Security patches arrive a week late. Home edition may ignore the policy.",
                false, false,
                RegOp.D("HKLM", PWU, "DeferFeatureUpdates", 1),
                RegOp.D("HKLM", PWU, "DeferFeatureUpdatesPeriodInDays", 365),
                RegOp.D("HKLM", PWU, "DeferQualityUpdates", 1),
                RegOp.D("HKLM", PWU, "DeferQualityUpdatesPeriodInDays", 7)));

            l.Add(Catalog.Mk("upd-no-msrt", Catalog.CatUpdates, Risk.Safe,
                "Skip the monthly Malicious Software Removal Tool",
                "Windows Update stops installing and running the monthly Malicious Software Removal Tool.",
                "MRT runs a full scan once a month right after Patch Tuesday. Defender already covers it.",
                "The MRT scan no longer runs.",
                false, false,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\MRT", "DontOfferThroughWUAU", 1)));
        }

        // ================================================================ EXTREME

        private static void Extreme(List<Tweak> l)
        {
            Tweak tsc = Catalog.Mk("x-tsc-enhanced", Catalog.CatExtreme, Risk.Moderate,
                "Enhanced TSC sync policy",
                "Keeps the CPU cores' clocks tightly in sync. (bcdedit tscsyncpolicy enhanced)",
                "Makes the kernel keep the CPU timestamp counters tightly in sync across cores, which helps timer-sensitive games on some multi-CCD Ryzen chips.",
                "Usually no visible change. Revert if you see anything odd.",
                true, false);
            tsc.ExtraProbe = delegate { return BcdHas("tscsyncpolicy", "Enhanced"); };
            tsc.ApplyExtra = delegate { Shell.Cmd("bcdedit /set tscsyncpolicy enhanced"); };
            tsc.RevertExtra = delegate { Shell.Cmd("bcdedit /deletevalue tscsyncpolicy"); };
            l.Add(tsc);

            l.Add(PowerSetting("x-cpu-idle-off", Catalog.CatExtreme, Risk.Aggressive, false,
                "Disable CPU idle states (plugged in)",
                "The CPU never goes to sleep between tasks when plugged in.",
                "The CPU never drops into a sleep state, so there is zero wake-up latency. This is a benchmark trick.",
                "Every core runs at full power all the time. Expect 20-40 W more and loud fans. Desktops only, and turn it off when you're done.",
                SubCpu, IdleDisable, 1));

            Add(l, OptionalService("x-gpu-energy", Catalog.CatExtreme, Risk.Moderate, "GpuEnergyDrv",
                "Disable the GPU energy driver",
                "Stops the kernel driver that estimates GPU power use for Task Manager.",
                "Task Manager's GPU power usage column goes blank.", false));
        }

        // ================================================================ SERVICES

        private static void Services(List<Tweak> l)
        {
            Add(l, OptionalService("svc-wisvc", Catalog.CatServices, Risk.Safe, "wisvc",
                "Disable Windows Insider service", "Stops the Insider program service.", "You can't join the Insider program until you turn it back on.", true));
            Add(l, OptionalService("svc-diaghub", Catalog.CatServices, Risk.Safe, "diagnosticshub.standardcollector.service",
                "Disable diagnostics hub collector", "Stops the ETW collector used by Visual Studio's profiler.", "Visual Studio's diagnostic tools can't capture.", true));
            Add(l, OptionalService("svc-ajrouter", Catalog.CatServices, Risk.Safe, "AJRouter",
                "Disable AllJoyn router", "Stops the AllJoyn IoT messaging service.", "Old AllJoyn smart home devices can't talk to the PC.", true));
            Add(l, OptionalService("svc-wpcmon", Catalog.CatServices, Risk.Safe, "WpcMonSvc",
                "Disable parental controls", "Stops the Family Safety monitoring service.", "Microsoft Family screen-time limits stop working on this PC.", true));
            Add(l, OptionalService("svc-workfolders", Catalog.CatServices, Risk.Safe, "workfolderssvc",
                "Disable Work Folders", "Stops the corporate Work Folders sync service.", "Work Folders sync stops. Nothing to do with OneDrive.", true));
            Add(l, OptionalService("svc-cscservice", Catalog.CatServices, Risk.Safe, "CscService",
                "Disable Offline Files", "Stops the Offline Files cache for network shares.", "Network share files aren't available offline.", true));
            Add(l, OptionalService("svc-nvtelemetry", Catalog.CatServices, Risk.Safe, "NvTelemetryContainer",
                "Disable NVIDIA telemetry", "Stops the NVIDIA telemetry container.", "Nothing. The driver and app work the same.", true));
            Add(l, OptionalService("svc-mixedreality", Catalog.CatServices, Risk.Safe, "MixedRealityOpenXRSvc",
                "Disable Mixed Reality OpenXR", "Stops the Windows Mixed Reality OpenXR service.", "Windows Mixed Reality headsets stop working. SteamVR on other headsets is fine.", true));
            Add(l, OptionalService("svc-irmon", Catalog.CatServices, Risk.Safe, "irmon",
                "Disable infrared monitor", "Stops the IrDA file transfer service.", "Infrared file transfer, if your PC even has a port.", true));

            Add(l, OptionalService("svc-wdi-system", Catalog.CatServices, Risk.Moderate, "WdiSystemHost",
                "Disable Diagnostic System Host", "Stops the other diagnostic host.", "Windows troubleshooters lose part of their data.", false));
            Add(l, OptionalService("svc-lfsvc", Catalog.CatServices, Risk.Moderate, "lfsvc",
                "Disable geolocation service", "Stops the location platform.", "Maps, weather and automatic time zone can't find you.", false));
            Add(l, OptionalService("svc-icssvc", Catalog.CatServices, Risk.Moderate, "icssvc",
                "Disable mobile hotspot", "Stops the service that shares your connection.", "You can't turn the PC into a hotspot.", false));
            Add(l, OptionalService("svc-ssdp", Catalog.CatServices, Risk.Moderate, "SSDPSRV",
                "Disable SSDP discovery", "Stops UPnP device discovery.", "Network media players, some printers and smart TVs stop showing up.", false));
            Add(l, OptionalService("svc-scard", Catalog.CatServices, Risk.Moderate, "SCardSvr",
                "Disable smart card service", "Stops smart card reader support.", "Smart cards and some USB security keys in smart card mode stop working.", false));
            Add(l, OptionalService("svc-stisvc", Catalog.CatServices, Risk.Moderate, "stisvc",
                "Disable Windows Image Acquisition", "Stops the WIA scanner service.", "Scanners stop working.", false));
            Add(l, OptionalService("svc-dusmsvc", Catalog.CatServices, Risk.Moderate, "DusmSvc",
                "Disable data usage service", "Stops per-app network usage tracking.", "The data usage page in Settings and metered connection limits stop working.", false));
            Add(l, OptionalService("svc-lxpsvc", Catalog.CatServices, Risk.Moderate, "LxpSvc",
                "Disable language experience service", "Stops the service that installs language features.", "You can't add new display languages until you turn it back on.", false));
            Add(l, OptionalService("svc-edgeupdate", Catalog.CatServices, Risk.Moderate, "edgeupdate",
                "Disable Edge updater", "Stops the Edge update service.", "Edge and WebView2 stop updating themselves. Other apps rely on WebView2, so check in now and then.", false));
            Add(l, OptionalService("svc-edgeupdatem", Catalog.CatServices, Risk.Moderate, "edgeupdatem",
                "Disable Edge updater (on-demand)", "Stops the second Edge update service.", "Same as above.", false));
        }

        // ================================================================ helpers

        private static void Add(List<Tweak> l, Tweak t)
        {
            if (t != null) l.Add(t);
        }

        /// <summary>
        /// Like Catalog.Service, but returns null when the service isn't installed.
        /// Writing Start=4 to a service that doesn't exist would create a broken,
        /// half-registered service key, so we just don't offer it.
        /// </summary>
        private static Tweak OptionalService(string id, string cat, Risk risk, string svc,
                                             string name, string what, string breaks, bool recommended)
        {
            if (!KeyExists("HKLM", PServices + "\\" + svc)) return null;
            return Catalog.Service(id, cat, risk, svc, name, what, breaks, recommended);
        }

        internal static bool KeyExists(string hive, string path)
        {
            try
            {
                using (RegistryKey k = Reg.Root(hive).OpenSubKey(path, false))
                    return k != null;
            }
            catch { return false; }
        }

        private static void RememberOnce(string key, string value)
        {
            if (State.Get(key, "") != "") return;
            State.Set(key, value);
            State.Save();
        }

        private static void RestoreRemembered(string key, string hive, string path, string name)
        {
            string snap = State.Get(key, "");
            if (snap == "") return;
            Reg.Restore(hive, path, name, snap);
            State.Remove(key);
            State.Save();
        }

        // "a=1;b=2;" style strings: set one pair, keep the rest.
        internal static string SetPair(string current, string key, string value)
        {
            StringBuilder sb = new StringBuilder();
            bool done = false;
            string[] parts = (current ?? "").Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                int eq = p.IndexOf('=');
                string k = eq > 0 ? p.Substring(0, eq) : p;
                if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                {
                    p = key + "=" + value;
                    done = true;
                }
                sb.Append(p).Append(';');
            }
            if (!done) sb.Append(key).Append('=').Append(value).Append(';');
            return sb.ToString();
        }

        private static bool BcdHas(string name, string value)
        {
            ShellResult r = Shell.Cmd("bcdedit /enum {current}");
            foreach (string raw in r.StdOut.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith(name, StringComparison.OrdinalIgnoreCase) &&
                    line.IndexOf(value, StringComparison.OrdinalIgnoreCase) > 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// A single powercfg value on the active plan, AC side only. Battery is
        /// left as it was on purpose: nobody wants their laptop cooking in a bag.
        /// </summary>
        private static Tweak PowerSetting(string id, string cat, Risk risk, bool recommended,
                                          string name, string what, string why, string breaks,
                                          string sub, string setting, int value)
        {
            Tweak t = Catalog.Mk(id, cat, risk, name, what, why, breaks, false, recommended);
            string stateKey = "pwr:" + id;

            t.ExtraProbe = delegate { return CurrentAcIndex(sub, setting) == value; };
            t.ApplyExtra = delegate
            {
                int before = CurrentAcIndex(sub, setting);
                if (before >= 0) RememberOnce(stateKey, before.ToString(CultureInfo.InvariantCulture));
                Shell.PowerCfg("/setacvalueindex SCHEME_CURRENT " + sub + " " + setting + " " + value);
                Shell.PowerCfg("/setactive SCHEME_CURRENT");
            };
            t.RevertExtra = delegate
            {
                string prior = State.Get(stateKey, "");
                if (prior == "") return;
                Shell.PowerCfg("/setacvalueindex SCHEME_CURRENT " + sub + " " + setting + " " + prior);
                Shell.PowerCfg("/setactive SCHEME_CURRENT");
                State.Remove(stateKey);
                State.Save();
            };
            return t;
        }

        /// <summary>
        /// Reads the AC index of one power setting. powercfg's labels are translated
        /// on non-English Windows, so instead of matching text this takes the last
        /// two hex numbers in the output, which are always AC then DC.
        /// </summary>
        internal static int CurrentAcIndex(string sub, string setting)
        {
            ShellResult r = Shell.PowerCfg("/query SCHEME_CURRENT " + sub + " " + setting);
            if (!r.Ok) return -1;
            List<int> hex = new List<int>();
            string s = r.StdOut;
            int at = 0;
            while ((at = s.IndexOf("0x", at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = at + 2;
                while (end < s.Length && Uri.IsHexDigit(s[end])) end++;
                int v;
                if (end > at + 2 && int.TryParse(s.Substring(at + 2, end - at - 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
                    hex.Add(v);
                at = end;
            }
            return hex.Count >= 2 ? hex[hex.Count - 2] : -1;
        }

        /// <summary>
        /// A NIC advanced property set across every physical adapter. The old value
        /// of each adapter is written down first so revert puts each one back
        /// individually, not to some guessed default.
        /// </summary>
        private static Tweak NicProperty(string id, Risk risk, bool recommended,
                                         string name, string what, string why, string breaks,
                                         string keywords, string value)
        {
            Tweak t = Catalog.Mk(id, Catalog.CatNetwork, risk, name, what, why, breaks, false, recommended);
            string stateKey = "nic:" + id;
            string[] keys = keywords.Split('|');
            string list = "'" + string.Join("','", keys) + "'";

            t.ExtraProbe = delegate { return State.GetBool("tweak:" + id, false); };
            t.ApplyExtra = delegate
            {
                string script =
                    "$ErrorActionPreference = 'SilentlyContinue'\n" +
                    "foreach ($a in Get-NetAdapter -Physical) {\n" +
                    "  foreach ($k in @(" + list + ")) {\n" +
                    "    $p = Get-NetAdapterAdvancedProperty -Name $a.Name -RegistryKeyword $k\n" +
                    "    if ($p) {\n" +
                    "      Write-Output ($a.Name + '|' + $k + '|' + ($p.RegistryValue -join ','))\n" +
                    "      Set-NetAdapterAdvancedProperty -Name $a.Name -RegistryKeyword $k -RegistryValue '" + value + "' -NoRestart\n" +
                    "    }\n" +
                    "  }\n" +
                    "}\n";
                ShellResult r = Shell.Ps(script);
                if (State.Get(stateKey, "") == "") State.Set(stateKey, r.StdOut.Trim());
                State.Save();
                RestartPhysicalAdapters();
            };
            t.RevertExtra = delegate
            {
                string saved = State.Get(stateKey, "");
                if (saved == "") return;
                StringBuilder sb = new StringBuilder("$ErrorActionPreference = 'SilentlyContinue'\n");
                foreach (string raw in saved.Split('\n'))
                {
                    string[] f = raw.Trim().Split('|');
                    if (f.Length != 3) continue;
                    sb.Append("Set-NetAdapterAdvancedProperty -Name '").Append(f[0].Replace("'", "''"))
                      .Append("' -RegistryKeyword '").Append(f[1].Replace("'", "''"))
                      .Append("' -RegistryValue '").Append(f[2].Replace("'", "''")).Append("' -NoRestart\n");
                }
                Shell.Ps(sb.ToString());
                State.Remove(stateKey);
                State.Save();
                RestartPhysicalAdapters();
            };
            return t;
        }

        private static void RestartPhysicalAdapters()
        {
            // Advanced properties only apply after the adapter restarts. That's a
            // two-second network blip, which beats asking for a reboot.
            Shell.Ps("Get-NetAdapter -Physical | Where-Object Status -eq 'Up' | Restart-NetAdapter -Confirm:$false -ErrorAction SilentlyContinue");
        }

        private static Tweak MmAgent(string id, Risk risk, bool recommended,
                                     string name, string what, string why, string breaks, string feature)
        {
            Tweak t = Catalog.Mk(id, Catalog.CatMemory, risk, name, what, why, breaks, true, recommended);
            t.ExtraProbe = delegate { return State.GetBool("tweak:" + id, false); };
            t.ApplyExtra = delegate
            {
                // MMAgent is configured through SysMain. With SysMain disabled the
                // cmdlet fails, so say so instead of quietly showing the switch as on.
                if (Reg.GetDword("HKLM", PServices + @"\SysMain", "Start", 2) == 4)
                    throw new InvalidOperationException("SysMain is disabled, and that already switches this off. Nothing to do.");
                ShellResult r = Shell.Ps("Disable-MMAgent -" + feature + " -ErrorAction Stop");
                if (!r.Ok) throw new InvalidOperationException("Disable-MMAgent failed: " + r.Trimmed);
            };
            t.RevertExtra = delegate { Shell.Ps("Enable-MMAgent -" + feature + " -ErrorAction SilentlyContinue"); };
            return t;
        }

        /// <summary>
        /// Disables a set of scheduled tasks. Only the ones that were enabled to
        /// begin with get re-enabled on revert.
        /// </summary>
        private static Tweak ScheduledTasks(string id, string cat, Risk risk, bool recommended,
                                            string name, string what, string why, string breaks,
                                            params string[] tasks)
        {
            Tweak t = Catalog.Mk(id, cat, risk, name, what, why, breaks, false, recommended);
            string stateKey = "tasks:" + id;

            t.ExtraProbe = delegate { return State.GetBool("tweak:" + id, false); };
            t.ApplyExtra = delegate
            {
                List<string> changed = new List<string>();
                for (int i = 0; i < tasks.Length; i++)
                {
                    ShellResult q = Shell.Run("schtasks.exe", "/Query /TN \"" + tasks[i] + "\" /XML", 15000);
                    if (!q.Ok) continue;                               // not on this build
                    if (q.StdOut.IndexOf("<Enabled>false</Enabled>", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (Shell.Run("schtasks.exe", "/Change /TN \"" + tasks[i] + "\" /Disable", 15000).Ok)
                        changed.Add(tasks[i]);
                }
                if (State.Get(stateKey, "") == "") State.Set(stateKey, string.Join("\n", changed.ToArray()));
                State.Save();
            };
            t.RevertExtra = delegate
            {
                foreach (string task in State.Get(stateKey, "").Split('\n'))
                    if (task.Trim().Length > 0)
                        Shell.Run("schtasks.exe", "/Change /TN \"" + task.Trim() + "\" /Enable", 15000);
                State.Remove(stateKey);
                State.Save();
            };
            return t;
        }

        private static long DeleteFiles(string dir, string pattern)
        {
            long freed = 0;
            if (!Directory.Exists(dir)) return 0;
            foreach (string f in Directory.GetFiles(dir, pattern))
            {
                try
                {
                    long n = new FileInfo(f).Length;
                    File.Delete(f);
                    freed += n;
                }
                catch { }  // in use - skip it, Explorer will rebuild it anyway
            }
            return freed;
        }

        private static long EmptyDirectory(string dir)
        {
            long freed = 0;
            if (!Directory.Exists(dir)) return 0;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        long n = new FileInfo(f).Length;
                        File.Delete(f);
                        freed += n;
                    }
                    catch { }
                }
            }
            catch { }
            return freed;
        }
    }
}
