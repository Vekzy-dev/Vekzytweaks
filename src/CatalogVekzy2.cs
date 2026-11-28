using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Win32;

namespace VekzyTweaks
{
    /// <summary>
    /// Second batch of VekzyTweaks additions, plus the bookkeeping that ties the
    /// whole catalog together: which tweaks lower your security (never run in
    /// bulk unless you say so) and which ones contradict each other.
    /// </summary>
    internal static partial class CatalogVekzy
    {
        /// <summary>
        /// Tweaks that switch off a security feature. Bulk runs leave these out
        /// unless you tick the box for them.
        /// </summary>
        private static readonly string[] SecurityIds =
        {
            "x-defender", "x-smartscreen", "x-uac", "x-firewall", "x-hvci-off", "x-vbs-off", "x-spectre",
            "upd-wuauserv", "upd-usosvc", "upd-waasmedic", "upd-policy", "upd-all",
            "ram-hypervisor-off"   // takes VBS and Memory Integrity down with it
        };

        /// <summary>Pairs that undo each other. Turning one on asks about the other.</summary>
        private static readonly string[,] ConflictPairs =
        {
            { "hibernate-off", "fast-startup" },        // Fast Startup *is* a hibernation file
            { "memory-8gb", "fast-startup" },           // the 8 GB profile drops hiberfil too
            { "hiberfile-reduced", "hibernate-off" },   // smaller hiberfil vs none at all
            { "hiberfile-reduced", "memory-8gb" },
            { "ram-bg-apps-policy", "background-apps" },// same thing, policy vs per-user switch
            { "sysmain-off", "mmagent-prelaunch-off" }, // with SysMain off, MMAgent can't be configured at all
            { "sysmain-off", "mmagent-compression-off" },
            { "sysmain-off", "mmagent-pagecombine-off" },
        };

        private static void Batch2(List<Tweak> l)
        {
            Gaming2(l);
            Network2(l);
            Power2(l);
            Privacy2(l);
            Explorer2(l);
            Storage2(l);
            Updates2(l);
            Services2(l);
        }

        /// <summary>Runs after the whole catalog exists: security flags, conflicts, pick fixes.</summary>
        internal static void Finish(List<Tweak> all)
        {
            Dictionary<string, Tweak> byId = new Dictionary<string, Tweak>(StringComparer.OrdinalIgnoreCase);
            foreach (Tweak t in all) byId[t.Id] = t;
            MoveCategories(all);

            foreach (string id in SecurityIds)
            {
                Tweak t;
                if (byId.TryGetValue(id, out t)) { t.LowersSecurity = true; t.Recommended = false; }
            }

            for (int i = 0; i < ConflictPairs.GetLength(0); i++)
            {
                Tweak a, b;
                if (!byId.TryGetValue(ConflictPairs[i, 0], out a) || !byId.TryGetValue(ConflictPairs[i, 1], out b)) continue;
                a.Conflicts.Add(b.Id);
                b.Conflicts.Add(a.Id);
                a.ConflictNames.Add(b.Name);
                b.ConflictNames.Add(a.Name);
            }

            // Full send used to switch on "Disable hibernation" and "Enable Fast
            // Startup" together. They can't both be true, and hibernation off is
            // the one that frees RAM-sized disk space, so Fast Startup stops being
            // a pick.
            Tweak fs;
            if (byId.TryGetValue("fast-startup", out fs)) fs.Recommended = false;

            // The 8 GB profile overrides the pagefile, prefetch and hibernation all
            // at once. That's a deliberate choice, not something a one-click
            // "apply everything recommended" should make for you.
            // Things nearly everyone wants, so they're part of the one-click set.
            foreach (string id in new string[] { "dark-mode", "show-extensions" })
            {
                Tweak e;
                if (byId.TryGetValue(id, out e)) e.Recommended = true;
            }

            // Not picks any more: each one breaks something people use every day.
            // They're all still there to switch on by hand, with the reason listed.
            //   background-apps   - new Teams, WhatsApp, Phone Link stop getting notifications
            //   svc-phone/messaging/smsrouter - Phone Link calls and texts
            //   svc-dps / svc-wdi - the network troubleshooter people reach for when Wi-Fi dies
            //   x-llmnr           - some printers and NAS boxes stop resolving by name
            //   x-rdp-host        - you can't remote into the PC
            //   pagefile-fixed    - an 8 GB cap can crash big games on 8-16 GB machines
            //   visual-fx         - Explorer can fall back to plain icons instead of thumbnails
            foreach (string id in new string[] { "background-apps", "svc-phone", "svc-messaging", "svc-smsrouter",
                                                 "svc-dps", "svc-wdi", "x-llmnr", "x-rdp-host", "pagefile-fixed", "visual-fx" })
            {
                Tweak e;
                if (byId.TryGetValue(id, out e)) e.Recommended = false;
            }

            // The 8 GB profile is a pick when there's RAM to spare (16 GB and up). Below
            // that it changes nothing useful and the pagefile cap is a real risk.
            double gb = 0;
            try { gb = Memory.Read().InstalledGb; } catch { }
            Tweak m8;
            if (byId.TryGetValue("memory-8gb", out m8)) m8.Recommended = gb >= 15.5;

            // Fewer svchost processes is the biggest "In use" drop Windows has. It's
            // what Windows itself does on machines under 3.5 GB.
            Tweak split;
            if (byId.TryGetValue("svchost-split", out split)) split.Recommended = true;

            // Laptops: nothing that pins clocks, keeps the GPU awake or kills
            // hibernation goes in the one-click set. Still there to switch on by hand.
            if (Catalog.HasBattery)
            {
                foreach (string id in new string[] { "cpu-min-state", "nvidia-maxperf", "hibernate-off", "hiberfile-reduced",
                                                     "epp-performance", "x-cpu-idle-off", "no-sleep" })
                {
                    Tweak e;
                    if (byId.TryGetValue(id, out e))
                    {
                        e.Recommended = false;
                        e.Breaks += " On this laptop: costs battery life and heat.";
                    }
                }
            }
        }

        // ================================================================ gaming

        private static void Gaming2(List<Tweak> l)
        {
            const string dxPath = @"Software\Microsoft\DirectX\UserGpuPreferences";
            Tweak vrr = Catalog.Mk("vrr-optimize", Catalog.CatGaming, Risk.Safe,
                "Variable refresh rate for every game",
                "Turns on VRROptimizeEnable in the DirectX user settings.",
                "Lets G-Sync / FreeSync work in DX11 games that don't support VRR themselves, so you get tear-free frames without V-Sync's input lag.",
                "Nothing if your monitor has no VRR. A few old games flicker; turn it off for those.",
                false, true);
            vrr.ExtraProbe = delegate
            {
                return Reg.GetString("HKCU", dxPath, "DirectXUserGlobalSettings", "")
                          .IndexOf("VRROptimizeEnable=1", StringComparison.OrdinalIgnoreCase) >= 0;
            };
            vrr.ApplyExtra = delegate
            {
                RememberOnce("dx.global.vrr", Reg.Snapshot("HKCU", dxPath, "DirectXUserGlobalSettings"));
                string cur = Reg.GetString("HKCU", dxPath, "DirectXUserGlobalSettings", "");
                Reg.SetString("HKCU", dxPath, "DirectXUserGlobalSettings", SetPair(cur, "VRROptimizeEnable", "1"));
            };
            vrr.RevertExtra = delegate
            {
                // Put only our key back, so this doesn't undo the windowed-games
                // switch that lives in the same string.
                string snap = State.Get("dx.global.vrr", "");
                string old = "0";
                int at = snap.IndexOf("VRROptimizeEnable=", StringComparison.OrdinalIgnoreCase);
                if (at >= 0 && at + 18 < snap.Length) old = snap.Substring(at + 18, 1);
                string cur = Reg.GetString("HKCU", dxPath, "DirectXUserGlobalSettings", "");
                Reg.SetString("HKCU", dxPath, "DirectXUserGlobalSettings", SetPair(cur, "VRROptimizeEnable", old));
                State.Remove("dx.global.vrr");
                State.Save();
            };
            l.Add(vrr);
        }

        // ================================================================ network

        private static void Network2(List<Tweak> l)
        {
            l.Add(Catalog.Mk("smb1-off", Catalog.CatNetwork, Risk.Safe,
                "Make sure SMBv1 is off",
                "Makes sure the old, insecure SMBv1 file sharing protocol is off.",
                "SMBv1 is the protocol WannaCry spread through. Modern Windows ships with it off, this makes sure nothing turned it back on.",
                "Very old NAS boxes and Windows XP machines can't reach your shares.",
                false, true,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters", "SMB1", 0)));

            l.Add(NicProperty("nic-wol-off", Risk.Safe, false,
                "Disable Wake-on-LAN",
                "The network card can't wake the PC from sleep any more.",
                "Network traffic can't wake your PC at 3 am any more. Also stops the \"why is my PC on\" mystery.",
                "You can't wake the PC remotely over the network.",
                "*WakeOnMagicPacket|*WakeOnPattern", "0"));
        }

        // ================================================================ power

        private static void Power2(List<Tweak> l)
        {
            l.Add(PowerSetting("usb3-lpm-off", Catalog.CatPower, Risk.Safe, true,
                "USB 3 link power saving off (plugged in)",
                "USB 3 Link Power Management = Off on AC.",
                "The usual cause of a wireless mouse or USB headset cutting out for a split second. The port never naps, so it never has to wake up.",
                "A watt or so more at idle when plugged in.",
                "2a737441-1930-4402-8d77-b2bebba308a3", "d4e98f31-5ffe-4ce1-be31-1b38b384c009", 0));

            l.Add(PowerSetting("wake-timers-off", Catalog.CatPower, Risk.Safe, true,
                "Don't let timers wake the PC",
                "Allow wake timers = Disable on AC.",
                "Stops scheduled maintenance and updates from waking a sleeping PC in the middle of the night.",
                "Scheduled tasks that need to wake the PC (like a recording) won't. Battery settings are untouched.",
                "238c9fa8-0aad-41ed-83f4-97be242c8f20", "bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d", 0));
        }

        // ================================================================ privacy

        private static void Privacy2(List<Tweak> l)
        {
            l.Add(Catalog.Mk("start-recommended-off", Catalog.CatPrivacy, Risk.Safe,
                "No tips and app ads in Start",
                "Removes tips and app ads from the Start menu.",
                "The Recommended section stops pushing tips and apps you didn't install.",
                "Nothing. Your recent files still show if you want them.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv, "Start_IrisRecommendations", 0)));

            l.Add(Catalog.Mk("start-account-nags-off", Catalog.CatPrivacy, Risk.Safe,
                "No account nags in Start",
                "Removes the \"back up your PC\" and \"sign in\" nags from Start.",
                "Removes the \"back up your PC\" and \"sign in to Microsoft\" badges on your profile picture.",
                "Nothing.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv, "Start_AccountNotifications", 0)));

            l.Add(Catalog.Mk("scoobe-off", Catalog.CatPrivacy, Risk.Safe,
                "No \"Let's finish setting up\" screen",
                "Stops the full-screen \"Let's finish setting up your device\" page after updates.",
                "Stops the full-screen setup nag that shows up after updates and pushes OneDrive, Microsoft 365 and Game Pass.",
                "Nothing.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0)));

            l.Add(Catalog.Mk("typing-insights-off", Catalog.CatPrivacy, Risk.Safe,
                "Disable typing insights",
                "Turns off typing insights (stats about your typing and autocorrect).",
                "Windows stops counting your keystrokes and autocorrections to show you stats.",
                "The typing insights page in Settings goes empty.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\input\Settings", "InsightsEnabled", 0)));

            const string env = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
            l.Add(Catalog.Mk("dev-telemetry-off", Catalog.CatPrivacy, Risk.Safe,
                "Opt out of PowerShell and .NET telemetry",
                "Stops PowerShell and .NET developer tools sending usage data.",
                "Every pwsh and dotnet launch otherwise phones home. Matters if you code.",
                "Nothing. Takes effect in newly opened terminals after you sign out and back in.",
                false, true,
                RegOp.S("HKLM", env, "POWERSHELL_TELEMETRY_OPTOUT", "1"),
                RegOp.S("HKLM", env, "DOTNET_CLI_TELEMETRY_OPTOUT", "1")));
        }

        // ================================================================ explorer

        private static void Explorer2(List<Tweak> l)
        {
            l.Add(Catalog.Mk("folder-discovery-off", Catalog.CatExplorer, Risk.Safe,
                "Stop Explorer guessing folder types",
                "FolderType=NotSpecified for all folders.",
                "Explorer reads files to decide if a folder is \"Pictures\" or \"Music\". On a big Downloads folder that's the green bar that crawls across the top for 10 seconds.",
                "Every folder uses the generic layout. You can still change the view per folder.",
                false, true,
                RegOp.S("HKCU", @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType", "NotSpecified")));

            l.Add(Catalog.Mk("net-thumbnails-off", Catalog.CatExplorer, Risk.Safe,
                "No thumbnails on network folders",
                "Network folders show icons instead of thumbnails, so they open faster.",
                "Opening a NAS folder full of videos no longer pulls every file over the network to draw a preview.",
                "Network folders show icons instead of previews.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "DisableThumbnailsOnNetworkFolders", 1)));

            l.Add(Catalog.Mk("no-net-crawling", Catalog.CatExplorer, Risk.Safe,
                "Don't scan the network for printers and shares",
                "Explorer stops searching your network for shared printers and folders by itself.",
                "Explorer stops hunting your network for shared folders and printers to add by itself.",
                "Shared printers aren't added automatically. Add them by hand once.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv, "NoNetCrawling", 1)));

            l.Add(Catalog.Mk("aero-shake-off", Catalog.CatExplorer, Risk.Safe,
                "Disable Aero Shake",
                "Shaking a window no longer minimises all the others.",
                "Shaking a window while you drag it no longer minimises everything else. Easy to trigger by accident in games and with a big mouse swipe.",
                "The shake-to-minimise gesture.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "DisallowShaking", 1)));

            l.Add(Catalog.Mk("snap-flyout-off", Catalog.CatExplorer, Risk.Safe,
                "No snap layout pop-up on the maximise button",
                "Hovering the maximise button no longer pops up the snap layouts menu.",
                "The layout grid stops popping up whenever your cursor rests on the maximise button.",
                "Win+Z still opens it.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "EnableSnapAssistFlyout", 0)));

            l.Add(Catalog.Mk("taskbar-left", Catalog.CatExplorer, Risk.Safe,
                "Taskbar icons on the left (Windows 11)",
                "Moves the Windows 11 taskbar icons and Start button to the left.",
                "Start where it used to be. Pure preference.",
                "Nothing.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "TaskbarAl", 0)));

            l.Add(Catalog.Mk("taskview-button-off", Catalog.CatExplorer, Risk.Safe,
                "Hide the Task View button",
                "Removes the Task View button from the taskbar.",
                "More taskbar room. Win+Tab still works.",
                "The button only.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "ShowTaskViewButton", 0)));

            l.Add(Catalog.Mk("search-icon-only", Catalog.CatExplorer, Risk.Safe,
                "Search as an icon, not a box",
                "Shows search as a small icon instead of a wide box on the taskbar.",
                "The wide search box shrinks to an icon and frees taskbar space. Pressing Win and typing still searches.",
                "Nothing.",
                false, false,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 1)));

            l.Add(Catalog.Mk("dark-mode", Catalog.CatExplorer, Risk.Safe,
                "Dark mode everywhere",
                "Puts Windows and your apps in dark mode.",
                "Easier on the eyes at night, and it matches this app.",
                "Nothing. Switch back any time.",
                false, false,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0),
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0)));

            l.Add(Catalog.Mk("show-hidden-files", Catalog.CatExplorer, Risk.Safe,
                "Show hidden files",
                "Shows hidden files and folders in File Explorer.",
                "You can see AppData and other hidden folders without digging through options.",
                "Hidden system clutter shows up, slightly faded.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "Hidden", 1)));
        }

        // ================================================================ storage

        private static void Storage2(List<Tweak> l)
        {
            Tweak trim = Catalog.Mk("trim-on", Catalog.CatStorage, Risk.Safe,
                "Make sure SSD TRIM is on",
                "Makes sure Windows tells your SSD about deleted files (TRIM), which keeps it fast. (fsutil)",
                "TRIM tells the SSD which blocks are free so writes stay fast. Some cloning tools and old guides turn it off, and an SSD without TRIM slowly gets slower.",
                "Nothing. Spinning hard drives just ignore it.",
                false, true);
            trim.ExtraProbe = delegate { return TrimState() == 0; };
            trim.ApplyExtra = delegate
            {
                int before = TrimState();
                if (before >= 0) RememberOnce("trim.prior", before.ToString(CultureInfo.InvariantCulture));
                Shell.Run("fsutil.exe", "behavior set DisableDeleteNotify 0", 15000);
            };
            trim.RevertExtra = delegate
            {
                string prior = State.Get("trim.prior", "");
                if (prior == "1") Shell.Run("fsutil.exe", "behavior set DisableDeleteNotify 1", 15000);
                State.Remove("trim.prior");
                State.Save();
            };
            l.Add(trim);

            Tweak dc = Catalog.Mk("deb-disk-cleanup", Catalog.CatDebloat, Risk.Safe,
                "Run Windows Disk Cleanup (safe categories)",
                "cleanmgr /sagerun with temp files, caches, error reports, dumps and old chkdsk files ticked.",
                "Windows' own cleaner, run with everything safe selected. Update backups and driver packages are deliberately left unticked so nothing becomes uninstallable.",
                "Deleted temp files are gone. Can take several minutes.",
                false, false);
            dc.OneShot = true;
            dc.ApplyExtra = delegate
            {
                const string vc = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches";
                string[] handlers =
                {
                    "Temporary Files", "Thumbnail Cache", "Delivery Optimization Files", "Windows Error Reporting Files",
                    "Temporary Setup Files", "Downloaded Program Files", "Internet Cache Files", "Old ChkDsk Files",
                    "System error memory dump files", "System error minidump files", "D3D Shader Cache",
                    "Setup Log Files", "Diagnostic Data Viewer database files", "Recycle Bin"
                };
                List<string> set = new List<string>();
                foreach (string h in handlers)
                {
                    if (h == "Recycle Bin") continue;      // that's its own, clearly-labelled job
                    if (!KeyExists("HKLM", vc + "\\" + h)) continue;
                    Reg.SetDword("HKLM", vc + "\\" + h, "StateFlags4242", 2);
                    set.Add(h);
                }
                try { Shell.Run("cleanmgr.exe", "/sagerun:4242", 20 * 60 * 1000); }
                finally
                {
                    // Don't leave our preset lying around in the registry.
                    foreach (string h in set) Reg.DeleteValue("HKLM", vc + "\\" + h, "StateFlags4242");
                }
            };
            l.Add(dc);
        }

        private static int TrimState()
        {
            // "NTFS DisableDeleteNotify = 0  (Allows TRIM ...)". The label after the
            // number is translated, the part before it isn't.
            ShellResult r = Shell.Run("fsutil.exe", "behavior query DisableDeleteNotify", 15000);
            foreach (string raw in r.StdOut.Split('\n'))
            {
                string line = raw.Trim();
                if (!line.StartsWith("NTFS", StringComparison.OrdinalIgnoreCase)) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string rest = line.Substring(eq + 1).Trim();
                if (rest.StartsWith("0")) return 0;
                if (rest.StartsWith("1")) return 1;
            }
            return -1;
        }

        // ================================================================ updates

        private static void Updates2(List<Tweak> l)
        {
            l.Add(Catalog.Mk("device-metadata-off", Catalog.CatUpdates, Risk.Safe,
                "Don't download device apps and icons",
                "Windows stops downloading manufacturer apps and pictures when you plug in a device.",
                "Plugging in a mouse or headset no longer pulls the manufacturer's companion app in the background.",
                "Devices show generic icons in Settings. Drivers still install.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata", "PreventDeviceMetadataFromNetwork", 1)));

            l.Add(Catalog.Mk("upd-no-early", Catalog.CatUpdates, Risk.Safe,
                "Don't get new features the day they ship",
                "Turns off \"Get the latest updates as soon as they're available\".",
                "Brand-new features are where the bugs are. You still get them, just once they've settled.",
                "New features arrive with the normal monthly update instead.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "IsContinuousInnovationOptedIn", 0)));
        }

        // ================================================================ services

        private static void Services2(List<Tweak> l)
        {
            Add(l, OptionalService("svc-troubleshooting", Catalog.CatServices, Risk.Safe, "TroubleshootingSvc",
                "Disable recommended troubleshooting", "Stops the service that runs troubleshooters on its own.", "Windows won't fix things automatically. You can still run troubleshooters by hand.", true));
            Add(l, OptionalService("svc-wercpl", Catalog.CatServices, Risk.Safe, "wercplsupport",
                "Disable problem reports panel", "Stops the Problem Reports control panel service.", "The Problem Reports history page.", true));
            Add(l, OptionalService("svc-semgr", Catalog.CatServices, Risk.Safe, "SEMgrSvc",
                "Disable NFC payments", "Stops the Payments and NFC/SE Manager.", "Tap-to-pay with the PC, which almost nobody has.", true));
            Add(l, OptionalService("svc-sharedreality", Catalog.CatServices, Risk.Safe, "SharedRealitySvc",
                "Disable spatial data service", "Stops the mixed reality spatial data service.", "Windows Mixed Reality.", true));
            Add(l, OptionalService("svc-perception-sim", Catalog.CatServices, Risk.Safe, "perceptionsimulation",
                "Disable perception simulation", "Stops the mixed reality simulator service.", "The mixed reality simulator for developers.", true));
            Add(l, OptionalService("svc-spectrum", Catalog.CatServices, Risk.Safe, "spectrum",
                "Disable Windows Perception", "Stops the spatial perception service.", "Windows Mixed Reality headsets.", true));
            Add(l, OptionalService("svc-autotime", Catalog.CatServices, Risk.Safe, "autotimesvc",
                "Disable cellular time", "Stops time sync from a mobile network.", "Only matters on PCs with a SIM card. Internet time sync still works.", true));
            Add(l, OptionalService("svc-embeddedmode", Catalog.CatServices, Risk.Safe, "embeddedmode",
                "Disable embedded mode", "Stops the IoT background app service.", "Nothing on a normal PC.", true));
            Add(l, OptionalService("svc-assignedaccess", Catalog.CatServices, Risk.Safe, "AssignedAccessManagerSvc",
                "Disable kiosk mode service", "Stops the Assigned Access (kiosk) manager.", "Kiosk mode.", true));
            Add(l, OptionalService("svc-naturalauth", Catalog.CatServices, Risk.Safe, "NaturalAuthentication",
                "Disable Dynamic Lock", "Stops the service that locks the PC when your phone walks away.", "Dynamic Lock.", false));
            Add(l, OptionalService("svc-fhsvc", Catalog.CatServices, Risk.Moderate, "fhsvc",
                "Disable File History", "Stops the File History backup service.", "File History backups stop. Use something else for backups.", false));
            Add(l, OptionalService("svc-pushtoinstall", Catalog.CatServices, Risk.Moderate, "PushToInstall",
                "Disable remote Store installs", "Stops installs pushed from the Store website.", "Clicking Install on the Store website won't install on this PC.", false));
            Add(l, OptionalService("svc-lmhosts", Catalog.CatServices, Risk.Moderate, "lmhosts",
                "Disable NetBIOS helper", "Stops the TCP/IP NetBIOS helper.", "Very old network shares that only work over NetBIOS.", false));
        }
    }
}
