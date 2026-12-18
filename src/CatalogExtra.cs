using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Win32;

namespace VekzyTweaks
{
    /// <summary>
    /// Second catalogue. The Update stack, the extreme latency tier, and the
    /// service cuts that the big tuning projects (AtlasOS, ReviOS, Ghost Spectre,
    /// winutil) all make. Same contract as the first file: every entry declares
    /// its values, its mechanism, and its cost. Extreme entries are off by default.
    /// </summary>
    internal static class CatalogExtra
    {
        private const string PServices = @"SYSTEM\CurrentControlSet\Services";
        private const string PWU = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        private const string PAU = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";
        private const string PMm = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
        private const string PDeviceGuard = @"SYSTEM\CurrentControlSet\Control\DeviceGuard";
        private const string PHvci = @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity";
        private const string PDefender = @"SOFTWARE\Policies\Microsoft\Windows Defender";
        private const string PDefenderRt = @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection";
        private const string PPower = @"SYSTEM\CurrentControlSet\Control\Power";
        private const string PFth = @"SOFTWARE\Microsoft\FTH";
        private const string PDns = @"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters";
        private const string PFileSystem = @"SYSTEM\CurrentControlSet\Control\FileSystem";
        private const string PExplorerAdv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string POneDrive = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string PCloudContent = @"SOFTWARE\Policies\Microsoft\Windows\CloudContent";
        private const string PWindowsSearch = @"SOFTWARE\Policies\Microsoft\Windows\Windows Search";
        private const string PEdge = @"SOFTWARE\Policies\Microsoft\Edge";
        private const string PTcpip = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters";

        private static string CurrentRelease()
        {
            const string nt = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            string v = Reg.GetString("HKLM", nt, "DisplayVersion", "");
            if (v.Length == 0) v = Reg.GetString("HKLM", nt, "ReleaseId", "");
            return v.Trim();
        }

        private static string CurrentProduct()
        {
            return Environment.OSVersion.Version.Build >= 22000 ? "Windows 11" : "Windows 10";
        }

        public static void Build(List<Tweak> l)
        {
            BuildUpdates(l);
            BuildExtreme(l);
            BuildServiceCuts(l);
        }

        // ================================================================ UPDATES

        private static void BuildUpdates(List<Tweak> l)
        {
            l.Add(Catalog.Mk("upd-wuauserv", Catalog.CatUpdates, Risk.Aggressive,
                "Disable Windows Update service",
                "Sets wuauserv to disabled and stops it.",
                "The update service scans, downloads and stages packages in the background on its own schedule.",
                "Windows Update stops entirely. Security patches must be installed manually. Windows Update Medic can re-enable it after a feature update.",
                false, false,
                RegOp.D("HKLM", PServices + "\\wuauserv", "Start", 4)));

            Tweak wu = l[l.Count - 1];
            wu.ApplyExtra = delegate { Shell.Sc("stop wuauserv"); Shell.Sc("config wuauserv start= disabled"); };
            wu.RevertExtra = delegate { Shell.Sc("config wuauserv start= demand"); };

            l.Add(Catalog.Mk("upd-usosvc", Catalog.CatUpdates, Risk.Aggressive,
                "Disable Update Orchestrator",
                "Sets UsoSvc to disabled.",
                "The orchestrator is what schedules and wakes the machine for update work.",
                "Scheduled update tasks stop running. Part of the same trade as disabling Windows Update.",
                false, false,
                RegOp.D("HKLM", PServices + "\\UsoSvc", "Start", 4)));

            Tweak uso = l[l.Count - 1];
            uso.ApplyExtra = delegate { Shell.Sc("stop UsoSvc"); Shell.Sc("config UsoSvc start= disabled"); };
            uso.RevertExtra = delegate { Shell.Sc("config UsoSvc start= automatic"); };

            l.Add(Catalog.Mk("upd-waasmedic", Catalog.CatUpdates, Risk.Aggressive,
                "Disable Update Medic",
                "Sets WaaSMedicSvc to disabled.",
                "Medic is the watchdog that repairs the update stack and re-enables services you turned off.",
                "This is the one that makes the other update tweaks stick. Requires ownership of the service key to hold.",
                false, false,
                RegOp.D("HKLM", PServices + "\\WaaSMedicSvc", "Start", 4)));

            Tweak medic = l[l.Count - 1];
            medic.ApplyExtra = delegate
            {
                Shell.Sc("stop WaaSMedicSvc");
                Shell.Sc("config WaaSMedicSvc start= disabled");
                // The key is owned by TrustedInstaller; take it so the Start value survives a repair pass.
                Shell.Ps(
                    "$k='HKLM:\\SYSTEM\\CurrentControlSet\\Services\\WaaSMedicSvc'\r\n" +
                    "try { $acl = Get-Acl $k; $acl.SetOwner([Security.Principal.NTAccount]'BUILTIN\\Administrators'); Set-Acl $k $acl } catch { }\r\n" +
                    "try { Set-ItemProperty $k -Name Start -Value 4 -ErrorAction Stop } catch { }");
            };
            medic.RevertExtra = delegate { Shell.Sc("config WaaSMedicSvc start= demand"); };

            l.Add(Catalog.Mk("upd-dosvc", Catalog.CatUpdates, Risk.Moderate,
                "Disable Delivery Optimization service",
                "Sets DoSvc to disabled.",
                "DoSvc is the peer-to-peer updater. It uploads and downloads in the background and holds RAM.",
                "Store and Windows Update downloads come only from Microsoft servers.",
                false, false,
                RegOp.D("HKLM", PServices + "\\DoSvc", "Start", 4)));

            Tweak dosvc = l[l.Count - 1];
            dosvc.ApplyExtra = delegate { Shell.Sc("stop DoSvc"); Shell.Sc("config DoSvc start= disabled"); };
            dosvc.RevertExtra = delegate { Shell.Sc("config DoSvc start= automatic"); };

            l.Add(Catalog.Mk("upd-policy", Catalog.CatUpdates, Risk.Moderate,
                "Block automatic update install",
                "Windows Update tells you about updates but never installs them on its own.",
                "Policy-level block. Survives service restarts and is easier to audit than a disabled service.",
                "Windows Update UI is hidden. Manual install still possible via a package.",
                false, false,
                RegOp.D("HKLM", PAU, "NoAutoUpdate", 1),
                RegOp.D("HKLM", PAU, "AUOptions", 2),
                RegOp.D("HKLM", PWU, "SetDisableUXWUAccess", 1)));

            l.Add(Catalog.Mk("upd-pin-build", Catalog.CatUpdates, Risk.Safe,
                "Pin the Windows build",
                "TargetReleaseVersion=1 pinned to the version you're on now (" + CurrentProduct() + " " + CurrentRelease() + ").",
                "Feature updates stop arriving. Quality updates still flow unless you also disable the service.",
                "The machine stays on this version until you unpin it. New features never land.",
                false, true,
                RegOp.D("HKLM", PWU, "TargetReleaseVersion", 1),
                // Windows wants the release name ("24H2"), not the build number, and
                // the product, or a Windows 11 PC gets treated as Windows 10.
                RegOp.S("HKLM", PWU, "ProductVersion", CurrentProduct()),
                RegOp.S("HKLM", PWU, "TargetReleaseVersionInfo", CurrentRelease())));

            // No release name to pin to (very old build): don't offer the pin at all.
            if (CurrentRelease().Length == 0) l.RemoveAt(l.Count - 1);

            l.Add(Catalog.Mk("upd-no-drivers", Catalog.CatUpdates, Risk.Safe,
                "Keep driver updates off Windows Update",
                "Windows Update stops installing drivers by itself. You can still get them from Device Manager or your GPU vendor.",
                "Windows Update pushing a GPU driver mid-session is one of the most common causes of a sudden frame-rate drop.",
                "Drivers must be installed from the vendor. This is the recommended setting for any tuned machine.",
                false, true,
                RegOp.D("HKLM", PWU, "ExcludeWUDriversInQualityUpdate", 1)));

            l.Add(Catalog.Mk("upd-no-restart", Catalog.CatUpdates, Risk.Safe,
                "No automatic restart after updates",
                "Windows never restarts by itself for updates while you are signed in.",
                "Stops the silent reboot that interrupts a game or a render.",
                "Updates wait for you to reboot.",
                false, true,
                RegOp.D("HKLM", PAU, "NoAutoRebootWithLoggedOnUsers", 1),
                RegOp.D("HKLM", PAU, "AlwaysAutoRebootAtScheduledTime", 0)));

            l.Add(Catalog.Mk("upd-store-auto", Catalog.CatUpdates, Risk.Safe,
                "Disable Store auto-updates",
                "Microsoft Store apps only update when you tell them to.",
                "Store apps update in the background and can replace a tuned component.",
                "Apps update only when you open the Store and press update.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\WindowsStore", "AutoDownload", 2),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\WindowsStore", "DisableAutoInstall", 1)));

            l.Add(Catalog.Mk("upd-all", Catalog.CatUpdates, Risk.Aggressive,
                "Disable updates (composite)",
                "Service, orchestrator, medic, delivery optimization and policy in one switch.",
                "The whole update stack off in one move, matching what the stripped builds ship.",
                "No security patches, no driver updates, no store updates until reverted. Windows Update Medic may re-enable itself after a feature update.",
                false, false));

            Tweak all = l[l.Count - 1];
            // Policy values go through the engine so undo restores what was there.
            // The old revert only reset two of the four, which left driver updates
            // blocked through Windows Update after "undo".
            all.Ops.Add(RegOp.D("HKLM", PAU, "NoAutoUpdate", 1));
            all.Ops.Add(RegOp.D("HKLM", PAU, "AUOptions", 2));
            all.Ops.Add(RegOp.D("HKLM", PWU, "SetDisableUXWUAccess", 1));
            all.Ops.Add(RegOp.D("HKLM", PWU, "ExcludeWUDriversInQualityUpdate", 1));
            all.ExtraProbe = delegate
            {
                return Reg.GetDword("HKLM", PServices + "\\wuauserv", "Start", 3) == 4 &&
                       Reg.GetDword("HKLM", PServices + "\\UsoSvc", "Start", 3) == 4;
            };
            all.ApplyExtra = delegate
            {
                string[] svcs = new string[] { "wuauserv", "UsoSvc", "WaaSMedicSvc", "DoSvc" };
                for (int i = 0; i < svcs.Length; i++)
                {
                    try { Reg.SetDword("HKLM", PServices + "\\" + svcs[i], "Start", 4); } catch { }
                    Shell.Sc("stop " + svcs[i]);
                    Shell.Sc("config " + svcs[i] + " start= disabled");
                }
                Logger.Ok("update stack disabled");
            };
            all.RevertExtra = delegate
            {
                string[] svcs = new string[] { "wuauserv", "UsoSvc", "WaaSMedicSvc", "DoSvc" };
                string[] start = new string[] { "demand", "automatic", "demand", "automatic" };
                for (int i = 0; i < svcs.Length; i++)
                {
                    Shell.Sc("config " + svcs[i] + " start= " + start[i]);
                    try { Reg.SetDword("HKLM", PServices + "\\" + svcs[i], "Start", i == 1 || i == 3 ? 2 : 3); } catch { }
                }
                Logger.Ok("update stack re-enabled");
            };
        }

        // ================================================================ EXTREME

        private static void BuildExtreme(List<Tweak> l)
        {
            l.Add(Catalog.Mk("x-ndu", Catalog.CatExtreme, Risk.Safe,
                "Disable NDU (network memory leak)",
                "Sets the NDU driver to disabled.",
                "NDU is the network data usage driver. It has a well documented pool leak that grows until reboot on busy connections.",
                "Windows data usage accounting per app stops being recorded. Networking is unaffected.",
                true, true,
                RegOp.D("HKLM", PServices + "\\Ndu", "Start", 4)));

            l.Add(Catalog.Mk("x-power-throttling", Catalog.CatExtreme, Risk.Safe,
                "Disable power throttling",
                "Stops Windows slowing down apps it thinks are in the background.",
                "Windows demotes background processes to low-power cores and lower clocks. This disables that mechanism entirely.",
                "Background apps run at full speed. Slightly more idle power.",
                true, true,
                RegOp.D("HKLM", PPower + "\\PowerThrottling", "PowerThrottlingOff", 1)));

            Tweak pt = l[l.Count - 1];
            pt.Ops.Clear();
            pt.Ops.Add(RegOp.D("HKLM", PPower + "\\PowerThrottling", "PowerThrottlingOff", 1));

            l.Add(Catalog.Mk("x-fth", Catalog.CatExtreme, Risk.Safe,
                "Disable Fault Tolerant Heap",
                "Turns off the Fault Tolerant Heap, which slows down apps that crashed before to keep them alive.",
                "FTH silently patches heap corruption in broken apps by slowing every allocation. On a healthy system it is pure overhead.",
                "An app with a real heap bug now crashes instead of being papered over. That is arguably better.",
                true, true,
                RegOp.D("HKLM", PFth, "Enabled", 0)));

            l.Add(Catalog.Mk("x-timer-coalesce", Catalog.CatExtreme, Risk.Safe,
                "Disable timer coalescing",
                "Sets the platform timer coalescing window to zero.",
                "Coalescing batches timer wakeups to save power. Every batched timer is a delayed wakeup.",
                "Higher idle power draw.",
                true, true,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel",
                        "TimerCoalescingWindow", 0)));

            l.Add(Catalog.Mk("x-hpet-off", Catalog.CatExtreme, Risk.Moderate,
                "Let the OS pick the timer source",
                "Lets Windows choose its own timer instead of a forced HPET. (bcdedit useplatformclock, disabledynamictick)",
                "A forced HPET platform clock adds latency to every timed operation. Letting the kernel choose TSC is faster on modern silicon.",
                "If the board has a broken TSC this can cause audio drift. Revert if so.",
                true, false));

            Tweak hpet = l[l.Count - 1];
            hpet.ApplyExtra = delegate
            {
                Shell.Cmd("bcdedit /deletevalue useplatformclock");
                Shell.Cmd("bcdedit /set disabledynamictick yes");
            };
            hpet.RevertExtra = delegate
            {
                Shell.Cmd("bcdedit /deletevalue disabledynamictick");
            };
            hpet.ExtraProbe = delegate
            {
                ShellResult r = Shell.Cmd("bcdedit /enum {current}");
                return r.StdOut.IndexOf("disabledynamictick      Yes", StringComparison.OrdinalIgnoreCase) >= 0;
            };

            l.Add(Catalog.Mk("x-msi", Catalog.CatExtreme, Risk.Moderate,
                "Force MSI interrupts",
                "Switches devices that support it to the faster, modern interrupt mode (MSI).",
                "Line-based interrupts are shared and serialised. Message-signalled interrupts are per-device queues, which removes contention between GPU, NIC and audio.",
                "A device with a broken MSI implementation can fail to start. Check Device Manager after reboot.",
                true, false));

            Tweak msi = l[l.Count - 1];
            msi.ExtraProbe = delegate
            {
                int on = 0, total = 0;
                Catalog.EachSubKey("HKLM", @"SYSTEM\CurrentControlSet\Enum\PCI", delegate(string dev, RegistryKey dk)
                {
                    Catalog.EachSubKey("HKLM", @"SYSTEM\CurrentControlSet\Enum\PCI\" + dev, delegate(string inst, RegistryKey ik)
                    {
                        string path = @"SYSTEM\CurrentControlSet\Enum\PCI\" + dev + "\\" + inst +
                                      @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
                        if (!Reg.ValueExists("HKLM", path, "MSISupported")) return;
                        total++;
                        if (Reg.GetDword("HKLM", path, "MSISupported", 0) == 1) on++;
                    });
                });
                return total > 0 && on == total;
            };
            msi.ApplyExtra = delegate
            {
                List<string> paths = new List<string>();
                Catalog.EachSubKey("HKLM", @"SYSTEM\CurrentControlSet\Enum\PCI", delegate(string dev, RegistryKey dk)
                {
                    Catalog.EachSubKey("HKLM", @"SYSTEM\CurrentControlSet\Enum\PCI\" + dev, delegate(string inst, RegistryKey ik)
                    {
                        string path = @"SYSTEM\CurrentControlSet\Enum\PCI\" + dev + "\\" + inst +
                                      @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
                        if (Reg.ValueExists("HKLM", path, "MSISupported")) paths.Add(path);
                    });
                });
                // Remember which devices were off, so revert only touches those.
                // Revert used to set 0 on every device, which also took MSI away from
                // GPUs and NVMe drives that ship with it on and can stop them starting.
                List<string> wasOff = new List<string>();
                int written = 0;
                for (int i = 0; i < paths.Count; i++)
                {
                    if (Reg.GetDword("HKLM", paths[i], "MSISupported", 0) == 1) continue;
                    wasOff.Add(paths[i]);
                    try { Reg.SetDword("HKLM", paths[i], "MSISupported", 1); written++; } catch { }
                }
                if (State.Get("msi.prior", "") == "")
                {
                    State.Set("msi.prior", wasOff.Count == 0 ? "-" : string.Join("|", wasOff.ToArray()));
                    State.Save();
                }
                Logger.Ok("msi enabled on " + written + " devices");
            };
            msi.RevertExtra = delegate
            {
                string prior = State.Get("msi.prior", "");
                if (prior == "")
                {
                    Logger.Warn("no record of which devices had MSI off, leaving MSI settings alone");
                    return;
                }
                if (prior != "-")
                {
                    foreach (string path in prior.Split('|'))
                    {
                        try
                        {
                            if (Reg.ValueExists("HKLM", path, "MSISupported"))
                                Reg.SetDword("HKLM", path, "MSISupported", 0);
                        }
                        catch { }
                    }
                }
                State.Remove("msi.prior");
                State.Save();
            };

            l.Add(Catalog.Mk("x-hvci-off", Catalog.CatExtreme, Risk.Aggressive,
                "Disable Memory Integrity (HVCI)",
                "Turns off Memory Integrity (Core isolation in Windows Security).",
                "HVCI runs every kernel page through a second translation layer. Turning it off is one of the larger CPU-side gains available.",
                "Kernel code integrity is no longer enforced at the hypervisor level. Some anti-cheat and DRM systems check for this.",
                true, false,
                RegOp.D("HKLM", PHvci, "Enabled", 0),
                RegOp.D("HKLM", PHvci, "WasEnabledBy", 0)));

            l.Add(Catalog.Mk("x-vbs-off", Catalog.CatExtreme, Risk.Aggressive,
                "Disable Virtualization Based Security",
                "Turns off Virtualization Based Security, the security layer that runs under Windows.",
                "VBS keeps a secure kernel running alongside Windows, which costs a slice of every memory access.",
                "Credential Guard and VBS-backed security features stop working. Some corporate policies will re-enable it.",
                true, false,
                RegOp.D("HKLM", PDeviceGuard, "EnableVirtualizationBasedSecurity", 0),
                RegOp.D("HKLM", PDeviceGuard, "RequirePlatformSecurityFeatures", 0),
                RegOp.D("HKLM", PDeviceGuard, "Locked", 0)));

            l.Add(Catalog.Mk("x-spectre", Catalog.CatExtreme, Risk.Aggressive,
                "Disable CPU vulnerability mitigations",
                "Turns off the Spectre and Meltdown protections in the CPU.",
                "The Spectre/Meltdown mitigations add a fence to a large number of kernel transitions. Disabling them is worth 5-30% on affected CPUs.",
                "The machine becomes vulnerable to speculative execution attacks that require local code execution. This is a real security trade, not a cosmetic one.",
                true, false,
                RegOp.D("HKLM", PMm, "FeatureSettingsOverride", 3),
                RegOp.D("HKLM", PMm, "FeatureSettingsOverrideMask", 3)));

            l.Add(Catalog.Mk("x-ipv6-off", Catalog.CatExtreme, Risk.Aggressive,
                "Disable IPv6",
                "Switches IPv6 off completely. Everything uses IPv4.",
                "Removes the IPv6 stack, its tunnels, and the dual-stack lookup path that can add a timeout before falling back to IPv4.",
                "Anything IPv6-only stops working. Some game launchers and Xbox networking need it. Not recommended on a machine that must 'just work'.",
                true, false,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters", "DisabledComponents", 255)));

            l.Add(Catalog.Mk("x-llmnr", Catalog.CatExtreme, Risk.Moderate,
                "Disable LLMNR",
                "Stops Windows shouting on the local network to find PC names (LLMNR).",
                "Link-local multicast name resolution broadcasts on every unresolved lookup, which is noise on a busy network.",
                "Local hostname resolution by name stops working on some networks.",
                true, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", 0)));

            l.Add(Catalog.Mk("x-netbios", Catalog.CatExtreme, Risk.Moderate,
                "Disable NetBIOS over TCP/IP",
                "Turns off the old NetBIOS name service on every network adapter.",
                "Removes the legacy name service broadcasts.",
                "Old LAN file sharing by NetBIOS name stops working. Modern SMB by IP or DNS is unaffected.",
                true, false));

            Tweak nb = l[l.Count - 1];
            nb.ApplyExtra = delegate
            {
                Catalog.EachSubKey("HKLM", @"SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces",
                    delegate(string name, RegistryKey k)
                    {
                        try { Reg.SetDword("HKLM", @"SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces\" + name, "NetbiosOptions", 2); }
                        catch { }
                    });
            };
            nb.RevertExtra = delegate
            {
                Catalog.EachSubKey("HKLM", @"SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces",
                    delegate(string name, RegistryKey k)
                    {
                        try { Reg.SetDword("HKLM", @"SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces\" + name, "NetbiosOptions", 0); }
                        catch { }
                    });
            };
            nb.ExtraProbe = delegate
            {
                bool any = false;
                Catalog.EachSubKey("HKLM", @"SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces",
                    delegate(string name, RegistryKey k)
                    {
                        if (Reg.GetDword("HKLM", @"SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces\" + name, "NetbiosOptions", 0) == 2) any = true;
                    });
                return any;
            };

            l.Add(Catalog.Mk("x-defender", Catalog.CatExtreme, Risk.Aggressive,
                "Disable Defender real-time scanning",
                "Turns off Microsoft Defender's real-time scanning.",
                "Real-time scanning hooks every file open. On a tuned machine it is a measurable part of every load.",
                "No antivirus. Tamper Protection must be off in the Security app first or the policy is ignored. This is the single biggest security trade in the list.",
                true, false,
                RegOp.D("HKLM", PDefender, "DisableAntiSpyware", 1),
                RegOp.D("HKLM", PDefenderRt, "DisableRealtimeMonitoring", 1),
                RegOp.D("HKLM", PDefenderRt, "DisableBehaviorMonitoring", 1),
                RegOp.D("HKLM", PDefenderRt, "DisableOnAccessProtection", 1),
                RegOp.D("HKLM", PDefenderRt, "DisableScanOnRealtimeEnable", 1)));

            Tweak def = l[l.Count - 1];
            def.ApplyExtra = delegate
            {
                Shell.Ps("try { Set-MpPreference -DisableRealtimeMonitoring $true -ErrorAction Stop } catch { }");
                Shell.Sc("config WinDefend start= disabled");
            };
            def.RevertExtra = delegate
            {
                Shell.Ps("try { Set-MpPreference -DisableRealtimeMonitoring $false -ErrorAction Stop } catch { }");
                Shell.Sc("config WinDefend start= automatic");
            };

            l.Add(Catalog.Mk("x-smartscreen", Catalog.CatExtreme, Risk.Moderate,
                "Disable SmartScreen",
                "SmartScreenEnabled=off plus the shell policy.",
                "SmartScreen hashes every downloaded binary and waits on a lookup before letting it run.",
                "No reputation warnings on downloaded files. You are the check.",
                false, false,
                RegOp.S("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "SmartScreenEnabled", "off"),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableSmartScreen", 0)));

            l.Add(Catalog.Mk("x-uac", Catalog.CatExtreme, Risk.Aggressive,
                "Disable UAC prompts",
                "Admin apps start without the \"Do you want to allow...\" prompt. UAC itself stays on.",
                "UAC is a secure-desktop switch on every elevation. It is not a per-frame cost, but it is a per-action cost.",
                "No elevation prompts. Apps elevate silently. This lowers the security boundary significantly.",
                true, false,
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "ConsentPromptBehaviorAdmin", 0),
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "PromptOnSecureDesktop", 0)));

            l.Add(Catalog.Mk("x-firewall", Catalog.CatExtreme, Risk.Aggressive,
                "Disable Windows Firewall",
                "Sets all three firewall profiles to off.",
                "The filter driver inspects every packet. Removing it is a small but real network path saving.",
                "No host firewall. Not recommended on a machine on an untrusted network.",
                false, false));

            Tweak fw = l[l.Count - 1];
            fw.ExtraProbe = delegate
            {
                ShellResult r = Shell.Cmd("netsh advfirewall show allprofiles state");
                return r.StdOut.IndexOf("State                                 OFF", StringComparison.OrdinalIgnoreCase) >= 0;
            };
            fw.ApplyExtra = delegate { Shell.Cmd("netsh advfirewall set allprofiles state off"); };
            fw.RevertExtra = delegate { Shell.Cmd("netsh advfirewall set allprofiles state on"); };

            l.Add(Catalog.Mk("x-reserved-storage", Catalog.CatExtreme, Risk.Safe,
                "Disable Reserved Storage",
                "Stops Windows keeping about 7 GB of disk space reserved for updates. (DISM reserved storage)",
                "Windows reserves up to 7 GB for update staging. On a full drive that is dead space.",
                "Updates need more free space at install time.",
                false, true));

            Tweak rs = l[l.Count - 1];
            rs.ExtraProbe = delegate
            {
                ShellResult r = Shell.Cmd("DISM /Online /Get-ReservedStorageState");
                return r.StdOut.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) >= 0;
            };
            rs.ApplyExtra = delegate { Shell.Cmd("DISM /Online /Set-ReservedStorageState /State:Disabled"); };
            rs.RevertExtra = delegate { Shell.Cmd("DISM /Online /Set-ReservedStorageState /State:Enabled"); };

            l.Add(Catalog.Mk("x-widgets", Catalog.CatExtreme, Risk.Safe,
                "Disable Widgets",
                "Removes the Widgets button and panel.",
                "The widgets board runs a WebView2 host that loads content and holds memory from boot.",
                "No widgets panel.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv, "TaskbarDa", 0),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0)));

            l.Add(Catalog.Mk("x-teams-chat", Catalog.CatExtreme, Risk.Safe,
                "Remove Teams chat from taskbar",
                "Removes the Teams chat button from the taskbar.",
                "The consumer Teams client runs a background process from boot.",
                "No chat icon. Teams itself still installs and runs if you open it.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv, "TaskbarMn", 0),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Chat", "ChatIcon", 3)));

            l.Add(Catalog.Mk("x-recall", Catalog.CatExtreme, Risk.Safe,
                "Disable Windows Recall",
                "Stops Recall taking and saving screenshots of everything you do.",
                "Recall snapshots the screen continuously on Copilot+ hardware and indexes it locally.",
                "No Recall history. On hardware without the NPU this changes nothing.",
                false, true,
                RegOp.D("HKCU", @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1)));

            l.Add(Catalog.Mk("x-search-highlights", Catalog.CatExtreme, Risk.Safe,
                "Disable Search highlights",
                "Removes the daily pictures and trending topics from the search box.",
                "Search highlights pull a web feed into the search box on every open.",
                "Search box shows no rotating content.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0),
                RegOp.D("HKLM", PWindowsSearch, "EnableDynamicContentInWSB", 0)));

            l.Add(Catalog.Mk("x-edge-preload", Catalog.CatExtreme, Risk.Moderate,
                "Disable Edge preload and startup boost",
                "Stops Edge from starting with Windows and staying open in the background.",
                "Edge keeps a set of processes resident so it opens instantly, whether or not you use it.",
                "Edge opens slightly slower the first time. Everything else is unaffected.",
                false, true,
                RegOp.D("HKLM", PEdge, "StartupBoostEnabled", 0),
                RegOp.D("HKLM", PEdge, "BackgroundModeEnabled", 0),
                RegOp.D("HKLM", PEdge, "AllowPrelaunch", 0),
                RegOp.D("HKLM", PEdge, "EdgeWalletCheckoutEnabled", 0)));

            l.Add(Catalog.Mk("x-onedrive", Catalog.CatExtreme, Risk.Moderate,
                "Remove OneDrive from startup",
                "Removes the OneDrive run entry and blocks file sync policy.",
                "OneDrive keeps a sync process and an indexer resident from logon.",
                "OneDrive stops syncing automatically. Files stay where they are; nothing is deleted.",
                false, false,
                RegOp.Del("HKCU", POneDrive, "OneDrive"),
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\OneDrive", "DisableFileSyncNGSC", 1)));

            l.Add(Catalog.Mk("x-longpaths", Catalog.CatExtreme, Risk.Safe,
                "Enable long path support",
                "Lets apps use file paths longer than 260 characters.",
                "Removes the 260-character path limit, which is a real source of failed builds and failed installs.",
                "Very old apps that assume MAX_PATH can misbehave. Rare.",
                false, true,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1)));

            l.Add(Catalog.Mk("x-doh", Catalog.CatExtreme, Risk.Safe,
                "Enable DNS over HTTPS",
                "Encrypts your DNS lookups when your DNS server supports it.",
                "Encrypts DNS lookups to a DoH-capable resolver, which also removes plaintext lookup interception.",
                "Needs a DoH-capable DNS server. Pair with the Cloudflare DNS tweak.",
                false, true,
                RegOp.D("HKLM", PDns, "EnableAutoDoh", 2)));

            l.Add(Catalog.Mk("x-modern-standby", Catalog.CatExtreme, Risk.Aggressive,
                "Disable Modern Standby",
                "Uses classic sleep instead of Modern Standby, on PCs that support it.",
                "Modern Standby keeps the machine in a low-power connected state instead of sleeping. It drains battery and delays wake.",
                "Sleep behaves like classic S3 on hardware that supports it. Some laptops ignore this entirely.",
                true, false,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Control\Power", "PlatformAoAcOverride", 0)));

            l.Add(Catalog.Mk("x-autoplay", Catalog.CatExtreme, Risk.Safe,
                "Disable AutoPlay",
                "Stops the pop-up asking what to do every time you plug in a USB stick or disc.",
                "Stops the shell from scanning and prompting on every removable device attach.",
                "No AutoPlay prompts. Open the drive manually.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers", "DisableAutoplay", 1),
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDriveTypeAutoRun", 255)));

            l.Add(Catalog.Mk("x-spotlight", Catalog.CatExtreme, Risk.Safe,
                "Disable Spotlight and lock screen tips",
                "Disables Windows Spotlight content and the lock screen overlay.",
                "Spotlight downloads images and content in the background.",
                "Lock screen shows a static image.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenEnabled", 0),
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenOverlayEnabled", 0),
                RegOp.D("HKLM", PCloudContent, "DisableSpotlightCollectionOnDesktop", 1)));

            l.Add(Catalog.Mk("x-store-bloat", Catalog.CatExtreme, Risk.Aggressive,
                "Remove preinstalled store apps",
                "Uninstalls a fixed list of promoted apps per user.",
                "Each promoted app is a background task, a scheduled job and a resident helper.",
                "Removed apps are gone for that user. Store can reinstall them. Nothing on the keep list is touched.",
                false, false));

            Tweak bloat = l[l.Count - 1];
            bloat.ExtraProbe = delegate
            {
                ShellResult r = Shell.Ps(
                    "try { (Get-AppxPackage -Name '*BingWeather*' -ErrorAction Stop | Measure-Object).Count } catch { '0' }");
                int n;
                return int.TryParse(r.Trimmed, out n) && n == 0;
            };
            bloat.ApplyExtra = delegate
            {
                string[] names = new string[]
                {
                    "Microsoft.BingWeather", "Microsoft.BingNews", "Microsoft.GetHelp",
                    "Microsoft.Getstarted", "Microsoft.MicrosoftOfficeHub", "Microsoft.MicrosoftSolitaireCollection",
                    "Microsoft.MixedReality.Portal", "Microsoft.OneConnect", "Microsoft.People",
                    "Microsoft.SkypeApp", "Microsoft.WindowsFeedbackHub", "Microsoft.YourPhone",
                    "Microsoft.Microsoft3DViewer", "Microsoft.Print3D", "Microsoft.MicrosoftStickyNotes",
                    "Microsoft.Todos", "Microsoft.PowerAutomateDesktop", "Microsoft.WindowsMaps",
                    "MicrosoftTeams", "MSTeams", "Clipchamp.Clipchamp"
                };
                string list = "";
                for (int i = 0; i < names.Length; i++)
                    list += "'" + names[i] + "',";
                list = list.TrimEnd(',');

                Shell.Ps(
                    "$names = @(" + list + ")\r\n" +
                    "foreach ($n in $names) {\r\n" +
                    "  Get-AppxPackage -Name $n -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue\r\n" +
                    "  Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue |\r\n" +
                    "    Where-Object { $_.DisplayName -eq $n } |\r\n" +
                    "    Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null\r\n" +
                    "}\r\n");
                Logger.Ok("store bloat removed");
            };

            l.Add(Catalog.Mk("x-remote-assist", Catalog.CatExtreme, Risk.Safe,
                "Disable Remote Assistance",
                "Turns off Remote Assistance invitations.",
                "Stops the help session listener and its DCOM surface.",
                "Remote Assistance invitations stop working. Quick Assist is a separate app and still works.",
                false, true,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0)));

            l.Add(Catalog.Mk("x-rdp-host", Catalog.CatExtreme, Risk.Moderate,
                "Disable Remote Desktop host",
                "Nobody can connect to this PC with Remote Desktop.",
                "The RDP listener is a network service that runs from boot.",
                "You cannot RDP into this machine. RDP client out is unaffected.",
                false, true,
                RegOp.D("HKLM", @"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", 1)));
        }

        // ============================================================ SERVICE CUTS

        private static void BuildServiceCuts(List<Tweak> l)
        {
            l.Add(Catalog.Service("svc-bits", Catalog.CatServices, Risk.Moderate, "BITS",
                "Disable Background Intelligent Transfer",
                "Stops the transfer service used by updates and some app updaters.",
                "Windows Update and some installers cannot download in the background.",
                false));

            l.Add(Catalog.Service("svc-cdpsvc", Catalog.CatServices, Risk.Moderate, "CDPSvc",
                "Disable Connected Devices Platform",
                "Stops the cross-device notification and activity bridge.",
                "Phone Link and cross-device features stop working.",
                false));

            l.Add(Catalog.Service("svc-wpnservice", Catalog.CatServices, Risk.Aggressive, "WpnService",
                "Disable push notification service",
                "Stops the Windows push notification platform.",
                "App notifications stop for Store apps. Discord, Steam and browsers have their own and are unaffected.",
                false));

            l.Add(Catalog.Service("svc-tabletinput", Catalog.CatServices, Risk.Moderate, "TabletInputService",
                "Disable touch keyboard and handwriting",
                "Stops the Tablet Input Service.",
                "On-screen keyboard and handwriting panel stop working. A physical keyboard is unaffected.",
                false));

            l.Add(Catalog.Service("svc-wallet", Catalog.CatServices, Risk.Safe, "WalletService",
                "Disable wallet service",
                "Stops the legacy wallet service.",
                "Nothing user-facing.",
                true));

            l.Add(Catalog.Service("svc-xblauth", Catalog.CatServices, Risk.Aggressive, "XblAuthManager",
                "Disable Xbox Live auth manager",
                "Stops the Xbox Live sign-in service.",
                "Xbox and Game Pass sign-in stops working. Game saves tied to Xbox Live stop syncing.",
                false));

            l.Add(Catalog.Service("svc-xblgamesave", Catalog.CatServices, Risk.Aggressive, "XblGameSave",
                "Disable Xbox Live game save",
                "Stops the cloud save sync service.",
                "Game saves stop syncing to the cloud.",
                false));

            l.Add(Catalog.Service("svc-xboxgip", Catalog.CatServices, Risk.Aggressive, "XboxGipSvc",
                "Disable Xbox accessory management",
                "Stops the Xbox controller accessory service.",
                "Xbox One and Series controllers may stop being detected.",
                false));

            l.Add(Catalog.Service("svc-phone", Catalog.CatServices, Risk.Safe, "PhoneSvc",
                "Disable phone service",
                "Stops the telephony service.",
                "Nothing on a desktop. Modem-based features stop.",
                true));

            l.Add(Catalog.Service("svc-sensordata", Catalog.CatServices, Risk.Moderate, "SensorDataService",
                "Disable sensor data service",
                "Stops the sensor aggregation service.",
                "Auto-rotate and ambient light adaptivity stop on tablets and laptops.",
                false));

            l.Add(Catalog.Service("svc-smsrouter", Catalog.CatServices, Risk.Safe, "SmsRouter",
                "Disable SMS router",
                "Stops the SMS routing service.",
                "Nothing on a machine without a cellular modem.",
                true));

            l.Add(Catalog.Service("svc-dps", Catalog.CatServices, Risk.Safe, "DPS",
                "Disable diagnostic policy service",
                "Stops the diagnostic policy engine.",
                "Windows troubleshooting wizards stop working.",
                true));

            l.Add(Catalog.Service("svc-wdi", Catalog.CatServices, Risk.Safe, "WdiServiceHost",
                "Disable diagnostic service host",
                "Stops the diagnostic service host.",
                "Troubleshooting packs stop running.",
                true));

            l.Add(Catalog.Service("svc-sharedaccess", Catalog.CatServices, Risk.Safe, "SharedAccess",
                "Disable Internet Connection Sharing",
                "Stops the ICS service.",
                "Internet Connection Sharing and mobile hotspot stop working.",
                false));

            l.Add(Catalog.Service("svc-appreadiness", Catalog.CatServices, Risk.Moderate, "AppReadiness",
                "Disable app readiness",
                "Stops the service that pre-stages Store apps on first logon.",
                "Store apps take longer to launch the first time after an update.",
                false));

            l.Add(Catalog.Service("svc-unistore", Catalog.CatServices, Risk.Moderate, "UnistoreSvc",
                "Disable user data storage",
                "Stops the unified store for app data.",
                "Some Store apps lose settings persistence between launches.",
                false));

            l.Add(Catalog.Service("svc-pimindex", Catalog.CatServices, Risk.Moderate, "PimIndexMaintenanceSvc",
                "Disable contact data index",
                "Stops the contact index maintenance service.",
                "People app search and contact suggestions stop.",
                false));

            l.Add(Catalog.Service("svc-messaging", Catalog.CatServices, Risk.Safe, "MessagingService",
                "Disable messaging service",
                "Stops the SMS/MMS messaging service.",
                "Nothing on a machine without a cellular modem.",
                true));

            l.Add(Catalog.Service("svc-cloudbackup", Catalog.CatServices, Risk.Safe, "CloudBackupRestoreSvc",
                "Disable cloud backup and restore",
                "Stops the settings backup service.",
                "Windows settings no longer sync to your Microsoft account.",
                false));

            l.Add(Catalog.Service("svc-printworkflow", Catalog.CatServices, Risk.Safe, "PrintWorkflow",
                "Disable print workflow",
                "Stops the print workflow service.",
                "Modern print dialogs from Store apps may not open. Classic printing via Spooler is unaffected.",
                false));

            l.Add(Catalog.Service("svc-remoteaccess", Catalog.CatServices, Risk.Safe, "RemoteAccess",
                "Disable routing and remote access",
                "Stops the RRAS service.",
                "VPN server roles stop. VPN client connections are unaffected.",
                true));
        }
    }
}
