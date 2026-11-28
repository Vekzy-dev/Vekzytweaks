using System;
using System.Collections.Generic;

namespace VekzyTweaks
{
    /// <summary>
    /// The debloat and disk-reclaim tier. These are the moves that strip an install
    /// down toward what a slim ISO ships with. Anything irreversible says so in its
    /// Breaks text, because a deleted component store backup does not come back.
    /// </summary>
    internal static class CatalogDebloat
    {
        public static void Build(List<Tweak> l)
        {
            BuildReclaim(l);
            BuildStrip(l);
        }

        // ------------------------------------------------------------ reclaim

        private static void BuildReclaim(List<Tweak> l)
        {
            l.Add(Catalog.Mk("deb-componentstore", Catalog.CatDebloat, Risk.Moderate,
                "Compact the component store",
                "Deletes the backups Windows keeps of every old update. (DISM /StartComponentCleanup /ResetBase)",
                "WinSxS keeps a full backup of every superseded update so patches can be uninstalled. On a two-year-old install that is 4-8 GB of dead weight.",
                "Installed updates can no longer be uninstalled. Windows Update will not re-offer them. This is irreversible.",
                false, true));

            Tweak cs = l[l.Count - 1];
            cs.OneShot = true;
            cs.ApplyExtra = delegate
            {
                ShellResult r = Shell.Cmd("dism /online /cleanup-image /startcomponentcleanup /resetbase");
                Logger.Ok("component cleanup exit " + r.ExitCode);
                Logger.Line(r.StdOut);
            };

            l.Add(Catalog.Mk("deb-superseded", Catalog.CatDebloat, Risk.Safe,
                "Remove superseded service pack backups",
                "Deletes old service pack backups. (DISM /SPSuperseded)",
                "Removes the service pack backup files that only exist so a service pack can be rolled back.",
                "The last service pack cannot be uninstalled.",
                false, true));

            Tweak sp = l[l.Count - 1];
            sp.OneShot = true;
            sp.ApplyExtra = delegate { Shell.Cmd("dism /online /cleanup-image /spsuperseded"); };

            l.Add(Catalog.Mk("deb-windowsold", Catalog.CatDebloat, Risk.Moderate,
                "Delete Windows.old",
                "Removes C:\\Windows.old entirely.",
                "A previous Windows install is kept for ten days for rollback. It is usually 10-30 GB.",
                "You can no longer roll back to the previous Windows version. Irreversible.",
                false, true));

            Tweak wo = l[l.Count - 1];
            wo.ExtraProbe = delegate { return !System.IO.Directory.Exists(@"C:\Windows.old"); };
            wo.ApplyExtra = delegate
            {
                Shell.Ps(
                    "takeown /f C:\\Windows.old /r /d y 2>$null | Out-Null\r\n" +
                    "icacls C:\\Windows.old /grant *S-1-5-32-544:F /t /c 2>$null | Out-Null\r\n" +
                    "try { Remove-Item -LiteralPath 'C:\\Windows.old' -Recurse -Force -ErrorAction Stop } catch { }\r\n" +
                    "Write-Output (Test-Path 'C:\\Windows.old')");
            };

            l.Add(Catalog.Mk("deb-compactos", Catalog.CatDebloat, Risk.Safe,
                "Enable Compact OS",
                "Stores Windows' own files compressed to free up disk space. (compact /compactos:always)",
                "Stores system binaries compressed. Typically 1.5-3 GB on a normal install, more on a small one.",
                "Small CPU cost on file access. On an SSD this is not measurable; on a slow CPU it can be.",
                false, true));

            Tweak co = l[l.Count - 1];
            co.ExtraProbe = delegate { return Storage.CompactOsState() == "on"; };
            co.ApplyExtra = delegate { Storage.CompactOs(true); };
            co.RevertExtra = delegate { Storage.CompactOs(false); };

            l.Add(Catalog.Mk("deb-temp", Catalog.CatDebloat, Risk.Safe,
                "Clear temp folders",
                "Empties %TEMP%, C:\\Windows\\Temp, Prefetch and the thumbnail cache.",
                "Temp files accumulate without bound. Prefetch and thumbnails rebuild themselves.",
                "Files locked by running processes are skipped, not forced.",
                false, true));

            Tweak tmp = l[l.Count - 1];
            tmp.OneShot = true;
            tmp.ApplyExtra = delegate
            {
                Storage.ReclaimResult r = Storage.ReclaimSafe(null);
                Logger.Ok("temp reclaim " + r.FreedGb + " GB");
            };

            l.Add(Catalog.Mk("deb-wucache", Catalog.CatDebloat, Risk.Safe,
                "Clear Windows Update cache",
                "Stops the update services, empties SoftwareDistribution\\Download, restarts them.",
                "Staged update payloads stay on disk after they install. Usually 1-6 GB.",
                "Nothing. Windows re-downloads if it needs to.",
                false, true));

            Tweak wu = l[l.Count - 1];
            wu.OneShot = true;
            wu.ApplyExtra = delegate
            {
                Shell.Sc("stop wuauserv");
                Shell.Sc("stop bits");
                Shell.Sc("stop DoSvc");
                System.Threading.Thread.Sleep(1200);
                Storage.ReclaimResult r = Storage.ReclaimSafe(null);
                Shell.Cmd("del /f /s /q C:\\Windows\\SoftwareDistribution\\Download\\*.*");
                Shell.Sc("start wuauserv");
                Shell.Sc("start bits");
                Logger.Ok("update cache cleared");
            };

            l.Add(Catalog.Mk("deb-dumps", Catalog.CatDebloat, Risk.Safe,
                "Clear crash dumps and error reports",
                "Deletes MEMORY.DMP, Minidump, and the WER queue.",
                "A single kernel dump is the size of your RAM. They accumulate.",
                "No crash history for diagnostics.",
                false, true));

            Tweak dp = l[l.Count - 1];
            dp.OneShot = true;
            dp.ApplyExtra = delegate
            {
                try { if (System.IO.File.Exists(@"C:\Windows\MEMORY.DMP")) System.IO.File.Delete(@"C:\Windows\MEMORY.DMP"); } catch { }
                Shell.Cmd("del /f /s /q C:\\Windows\\Minidump\\*.*");
                Shell.Cmd("del /f /s /q \"C:\\ProgramData\\Microsoft\\Windows\\WER\\ReportQueue\\*.*\"");
                Shell.Cmd("del /f /s /q \"C:\\ProgramData\\Microsoft\\Windows\\WER\\ReportArchive\\*.*\"");
            };

            l.Add(Catalog.Mk("deb-logs", Catalog.CatDebloat, Risk.Safe,
                "Clear servicing and setup logs",
                "Empties C:\\Windows\\Logs\\CBS and the DISM logs.",
                "CBS logs alone reach several GB on a machine that has taken many updates.",
                "No servicing history. Nothing else reads these.",
                false, true));

            Tweak lg = l[l.Count - 1];
            lg.OneShot = true;
            lg.ApplyExtra = delegate
            {
                Shell.Cmd("del /f /s /q C:\\Windows\\Logs\\CBS\\*.*");
                // Panther is left alone: it holds the state of an in-progress Windows
                // upgrade, and emptying it mid-upgrade can break the upgrade.
                Shell.Cmd("del /f /s /q C:\\Windows\\Logs\\DISM\\*.*");
            };

            l.Add(Catalog.Mk("deb-restore-limit", Catalog.CatDebloat, Risk.Safe,
                "Cap System Restore at 3%",
                "Limits System Restore to 3% of the drive. Older restore points are dropped first. (vssadmin)",
                "System Restore defaults to up to 10% of a large drive. On 1 TB that is 100 GB of old snapshots.",
                "Fewer historical restore points. The most recent ones are kept.",
                false, true));

            Tweak rl = l[l.Count - 1];
            rl.OneShot = true;
            rl.ApplyExtra = delegate { Storage.LimitRestorePoints(3); };

            l.Add(Catalog.Mk("deb-shadow", Catalog.CatDebloat, Risk.Aggressive,
                "Delete all shadow copies",
                "Deletes every restore point and every previous version of your files on the system drive.",
                "Shadow copies can be tens of GB.",
                "Every previous version of every file is gone. System Restore points are destroyed. Irreversible.",
                false, false));

            Tweak sh = l[l.Count - 1];
            sh.OneShot = true;
            sh.ApplyExtra = delegate { Shell.Cmd("vssadmin delete shadows /for=C: /all /quiet"); };
        }

        // --------------------------------------------------------------- strip

        private static void BuildStrip(List<Tweak> l)
        {
            l.Add(Catalog.Mk("deb-provisioned", Catalog.CatDebloat, Risk.Aggressive,
                "Remove provisioned store apps",
                "Removes 27 promoted Appx packages for every user and from the provisioned image.",
                "A provisioned package is staged into the image, so a new user account gets it too. Removing only the per-user copy leaves the weight behind.",
                "Those apps are gone for existing and future accounts. Store can reinstall them.",
                false, false));

            Tweak pv = l[l.Count - 1];
            pv.ExtraProbe = delegate
            {
                ShellResult r = Shell.Ps(
                    "(Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -eq 'Microsoft.BingWeather' } | Measure-Object).Count");
                int n;
                return int.TryParse(r.Trimmed, out n) && n == 0;
            };
            pv.ApplyExtra = delegate { Storage.RemoveProvisionedBloat(null); };

            l.Add(Catalog.Mk("deb-onedrive", Catalog.CatDebloat, Risk.Moderate,
                "Uninstall OneDrive",
                "Runs the OneDrive setup binary with /uninstall and kills the process.",
                "OneDrive keeps a sync engine, an indexer and a shell extension resident from logon.",
                "Cloud sync stops. Files already on disk stay. Local account unaffected.",
                false, false));

            Tweak od = l[l.Count - 1];
            od.ExtraProbe = delegate { return !System.IO.Directory.Exists(@"C:\Program Files\Microsoft OneDrive"); };
            od.ApplyExtra = delegate { Storage.RemoveOneDrive(); };

            l.Add(Catalog.Mk("deb-cortana", Catalog.CatDebloat, Risk.Safe,
                "Remove Cortana",
                "Removes the Cortana Appx package and its provisioned entry.",
                "Cortana runs a background process and a search integration that no longer does anything useful.",
                "Cortana is gone. Start menu search is unaffected.",
                false, true));

            Tweak ct = l[l.Count - 1];
            ct.ExtraProbe = delegate
            {
                ShellResult r = Shell.Ps("(Get-AppxPackage -Name 'Microsoft.549981C3F5F10' -ErrorAction SilentlyContinue | Measure-Object).Count");
                int n;
                return int.TryParse(r.Trimmed, out n) && n == 0;
            };
            ct.ApplyExtra = delegate
            {
                Shell.Ps(
                    "Get-AppxPackage -Name 'Microsoft.549981C3F5F10' -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue\r\n" +
                    "Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue |\r\n" +
                    "  Where-Object { $_.DisplayName -eq 'Microsoft.549981C3F5F10' } |\r\n" +
                    "  Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null");
            };

            l.Add(Catalog.Mk("deb-store-cache", Catalog.CatDebloat, Risk.Safe,
                "Clear the Store cache",
                "Resets the Microsoft Store and empties its download cache. (wsreset)",
                "The Store cache grows to several GB and is never pruned.",
                "Store re-caches on next open.",
                false, true));

            Tweak sc = l[l.Count - 1];
            sc.OneShot = true;
            sc.ApplyExtra = delegate
            {
                Shell.Cmd("wsreset -i");
                Shell.Cmd("del /f /s /q \"%LOCALAPPDATA%\\Packages\\Microsoft.WindowsStore_8wekyb3d8bbwe\\LocalCache\\*.*\"");
            };

            l.Add(Catalog.Mk("deb-fontcache", Catalog.CatDebloat, Risk.Safe,
                "Rebuild the font cache",
                "Deletes the font cache files so Windows rebuilds them.",
                "A stale font cache can grow and cause slow app launches.",
                "First app launch after this is slower while the cache rebuilds.",
                false, true));

            Tweak fc = l[l.Count - 1];
            fc.OneShot = true;
            fc.ApplyExtra = delegate
            {
                Shell.Sc("stop FontCache");
                Shell.Cmd("del /f /q C:\\Windows\\ServiceProfiles\\LocalService\\AppData\\Local\\FontCache\\*.*");
                Shell.Sc("start FontCache");
            };

            l.Add(Catalog.Mk("deb-old-drivers", Catalog.CatDebloat, Risk.Aggressive,
                "Remove unused driver packages",
                "Deletes old driver installers that no device uses any more. Drivers in use are always kept. (pnputil)",
                "Every GPU driver install leaves the previous package in the DriverStore. Three driver generations is 2-4 GB.",
                "Drivers in use are kept, but a package for a device that is unplugged right now (dock, printer, controller) is deleted and has to be downloaded again. Irreversible.",
                false, false));

            Tweak dr = l[l.Count - 1];
            dr.OneShot = true;
            dr.ApplyExtra = delegate
            {
                // Every INF bound to a device (plugged in or not) is in use and must stay.
                // Deleting those with /uninstall /force is what knocked GPUs back to the
                // Microsoft Basic Display Adapter (1024x768, no acceleration).
                ShellResult devs = Shell.Cmd("pnputil /enum-devices");
                if (!devs.Ok || devs.StdOut.IndexOf("Driver Name:", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Logger.Warn("could not list device drivers, skipping driver cleanup to be safe");
                    return;
                }
                HashSet<string> inUse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string raw in devs.StdOut.Split('\n'))
                {
                    string s = raw.Trim();
                    if (!s.StartsWith("Driver Name:", StringComparison.OrdinalIgnoreCase)) continue;
                    inUse.Add(s.Substring(s.IndexOf(':') + 1).Trim());
                }

                ShellResult list = Shell.Cmd("pnputil /enum-drivers");
                string[] lines = list.StdOut.Split('\n');
                int removed = 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    string s = lines[i].Trim();
                    if (!s.StartsWith("Published Name:", StringComparison.OrdinalIgnoreCase)) continue;
                    string inf = s.Substring(s.IndexOf(':') + 1).Trim();
                    if (inf.Length == 0 || !inf.EndsWith(".inf", StringComparison.OrdinalIgnoreCase)) continue;
                    if (inUse.Contains(inf)) continue;
                    // No /uninstall and no /force: pnputil itself refuses anything still in use.
                    ShellResult del = Shell.Cmd("pnputil /delete-driver " + inf);
                    if (del.Ok) removed++;
                }
                Logger.Ok("unused driver packages removed: " + removed + " (kept " + inUse.Count + " in use)");
            };

            l.Add(Catalog.Mk("deb-edge", Catalog.CatDebloat, Risk.Aggressive,
                "Remove Microsoft Edge",
                "Runs the Edge uninstaller for the machine install.",
                "Edge runs several resident processes, an updater service and a scheduled task even if you never open it.",
                "WebView2-dependent apps break. Some Windows help and search links stop opening. Install WebView2 runtime separately if you need it.",
                false, false));

            Tweak ed = l[l.Count - 1];
            ed.ExtraProbe = delegate { return !System.IO.Directory.Exists(@"C:\Program Files (x86)\Microsoft\Edge\Application"); };
            ed.ApplyExtra = delegate
            {
                string[] setups = new string[]
                {
                    @"C:\Program Files (x86)\Microsoft\Edge\Application\*\Installer\setup.exe",
                    @"C:\Program Files\Microsoft\Edge\Application\*\Installer\setup.exe"
                };
                for (int i = 0; i < setups.Length; i++)
                {
                    try
                    {
                        string[] found = System.IO.Directory.GetFiles(
                            System.IO.Path.GetDirectoryName(setups[i].Replace(@"\*\Installer\setup.exe", "")),
                            "setup.exe", System.IO.SearchOption.AllDirectories);
                        for (int j = 0; j < found.Length; j++)
                        {
                            if (found[j].IndexOf("Edge", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            Shell.Run(found[j], "--uninstall --system-level --verbose-logging --force-uninstall", 120000);
                        }
                    }
                    catch { }
                }
                Shell.Cmd("taskkill /f /im msedge.exe");
                Shell.Sc("config MicrosoftEdgeElevationService start= disabled");
                Shell.Sc("config edgeupdate start= disabled");
                Shell.Sc("config edgeupdatem start= disabled");
            };

            l.Add(Catalog.Mk("deb-langpacks", Catalog.CatDebloat, Risk.Moderate,
                "Remove unused language packs",
                "Removes installed language packs other than the system language.",
                "Each language pack stages fonts, speech models and input handlers - often 1-2 GB each.",
                "You cannot switch Windows display language to the removed ones without reinstalling them.",
                false, false));

            Tweak lp = l[l.Count - 1];
            lp.OneShot = true;
            lp.ApplyExtra = delegate
            {
                Shell.Ps(
                    "$sys = (Get-WinSystemLocale).Name\r\n" +
                    "Get-InstalledLanguage | Where-Object { $_.LanguageId -ne $sys } | ForEach-Object {\r\n" +
                    "  try { $_.LanguageId | Remove-InstalledLanguage -ErrorAction Stop } catch { }\r\n" +
                    "}\r\n");
            };

            l.Add(Catalog.Mk("deb-all", Catalog.CatDebloat, Risk.Aggressive,
                "Full debloat (composite)",
                "Runs every safe reclaim step plus the component store compaction, provisioned app removal and OneDrive uninstall.",
                "This is the move that gets an install close to a slim ISO's footprint: dead update backups, staged apps, cloud sync, temp, logs and dumps all go.",
                "Component store backups are gone permanently. Provisioned apps and OneDrive are removed. Takes 10-20 minutes.",
                false, false));

            Tweak all = l[l.Count - 1];
            all.OneShot = true;
            all.ApplyExtra = delegate
            {
                Storage.ReclaimSafe(null);
                Shell.Sc("stop wuauserv");
                Shell.Sc("stop bits");
                Storage.ReclaimSafe(null);
                Shell.Cmd("del /f /s /q C:\\Windows\\SoftwareDistribution\\Download\\*.*");
                Shell.Sc("start wuauserv");
                Shell.Sc("start bits");
                Shell.Cmd("dism /online /cleanup-image /spsuperseded");
                Shell.Cmd("dism /online /cleanup-image /startcomponentcleanup /resetbase");
                Storage.RemoveProvisionedBloat(null);
                Storage.RemoveOneDrive();
                Storage.CompactOs(true);
                Storage.LimitRestorePoints(3);
                Logger.Ok("full debloat complete");
            };
        }
    }
}
