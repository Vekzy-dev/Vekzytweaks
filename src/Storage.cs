using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VekzyTweaks
{
    public sealed class SpaceEntry
    {
        public string Name = "";
        public string Path = "";
        public long Bytes = -1;     // -1 = not present
        public bool Reclaimable;
        public string Note = "";
        public bool Safe;

        public double Gb { get { return Bytes <= 0 ? 0 : Math.Round(Bytes / 1024.0 / 1024.0 / 1024.0, 2); } }
        public double Mb { get { return Bytes <= 0 ? 0 : Math.Round(Bytes / 1024.0 / 1024.0, 0); } }
        public bool Exists { get { return Bytes > 0; } }
    }

    public sealed class SpaceReport
    {
        public string Drive = "C:";
        public double FreeGb;
        public double TotalGb;
        public List<SpaceEntry> Entries = new List<SpaceEntry>();
        public string ComponentStore = "";

        public double ReclaimableGb
        {
            get
            {
                double sum = 0;
                for (int i = 0; i < Entries.Count; i++)
                    if (Entries[i].Reclaimable && Entries[i].Exists) sum += Entries[i].Gb;
                return Math.Round(sum, 2);
            }
        }
    }

    /// <summary>
    /// Disk measurement and reclamation. Every action here deletes something, so
    /// each one is measured before it runs and reports what it freed.
    /// </summary>
    public static class Storage
    {
        private static readonly string[] Targets = new string[]
        {
            "Windows.old|C:\\Windows.old",
            "hiberfil.sys|C:\\hiberfil.sys",
            "pagefile.sys|C:\\pagefile.sys",
            "WU downloads|C:\\Windows\\SoftwareDistribution\\Download",
            "Delivery Optimization|C:\\Windows\\SoftwareDistribution\\DeliveryOptimization",
            "Installer cache|C:\\Windows\\Installer",
            "DriverStore|C:\\Windows\\System32\\DriverStore\\FileRepository",
            "Windows Temp|C:\\Windows\\Temp",
            "User Temp|%TEMP%",
            "Prefetch|C:\\Windows\\Prefetch",
            "Windows Logs|C:\\Windows\\Logs",
            "CBS Logs|C:\\Windows\\Logs\\CBS",
            "Minidumps|C:\\Windows\\Minidump",
            "MEMORY.DMP|C:\\Windows\\MEMORY.DMP",
            "Error Reporting|C:\\ProgramData\\Microsoft\\Windows\\WER",
            "Thumbnail cache|%LOCALAPPDATA%\\Microsoft\\Windows\\Explorer"
        };

        // ------------------------------------------------------------- measure

        public static SpaceReport Report()
        {
            SpaceReport r = new SpaceReport();

            try
            {
                DriveInfo d = new DriveInfo("C");
                r.FreeGb = Math.Round(d.AvailableFreeSpace / 1024.0 / 1024.0 / 1024.0, 2);
                r.TotalGb = Math.Round(d.TotalSize / 1024.0 / 1024.0 / 1024.0, 2);
            }
            catch { }

            Dictionary<string, long> sizes = Measure(Targets);

            for (int i = 0; i < Targets.Length; i++)
            {
                string[] parts = Targets[i].Split('|');
                SpaceEntry e = new SpaceEntry();
                e.Name = parts[0];
                e.Path = parts[1];
                long v;
                e.Bytes = sizes.TryGetValue(parts[0], out v) ? v : -1;
                r.Entries.Add(e);
            }

            // flags: what can go, and whether it costs anything
            Flag(r, "Windows.old", true, true, "previous Windows install, gone for good");
            Flag(r, "hiberfil.sys", true, false, "needs hibernation off first");
            Flag(r, "WU downloads", true, true, "staged update packages, re-downloaded if needed");
            Flag(r, "Delivery Optimization", true, true, "peer update cache");
            Flag(r, "Installer cache", false, false, "leaving this alone - uninstallers depend on it");
            Flag(r, "DriverStore", false, false, "leaving this alone - removing packages breaks devices");
            Flag(r, "Windows Temp", true, true, "in-use files are skipped");
            Flag(r, "User Temp", true, true, "in-use files are skipped");
            Flag(r, "Prefetch", true, true, "rebuilt on next boot");
            Flag(r, "Windows Logs", true, true, "old logs");
            Flag(r, "CBS Logs", true, true, "servicing logs");
            Flag(r, "Minidumps", true, true, "crash dumps");
            Flag(r, "MEMORY.DMP", true, true, "full kernel dump");
            Flag(r, "Error Reporting", true, true, "queued crash reports");
            Flag(r, "Thumbnail cache", true, true, "rebuilt on demand");

            // component store via DISM - measuring WinSxS by hand takes minutes
            ShellResult dism = Shell.Cmd("dism /online /cleanup-image /analyzecomponentstore");
            string store = ParseComponentStore(dism.StdOut);
            if (store.Length == 0)
            {
                // DISM needs elevation. Fall back to a direct measure so the report
                // is still useful from an unelevated run.
                Dictionary<string, long> sx = Measure(new string[] { "WinSxS|C:\\Windows\\WinSxS" });
                long bytes;
                if (sx.TryGetValue("WinSxS", out bytes) && bytes > 0)
                    store = Math.Round(bytes / 1024.0 / 1024.0 / 1024.0, 2) + " GB (direct measure)";
            }
            r.ComponentStore = store;

            SpaceEntry cs = new SpaceEntry();
            cs.Name = "Component store (WinSxS)";
            cs.Path = "C:\\Windows\\WinSxS";
            cs.Bytes = ParseGbToBytes(store);
            cs.Reclaimable = true;
            cs.Safe = true;
            cs.Note = store.Length > 0 ? store : "analysis unavailable";
            r.Entries.Insert(0, cs);

            Logger.Section("storage report");
            Logger.Line("free " + r.FreeGb + " GB of " + r.TotalGb + " GB, reclaimable ~" + r.ReclaimableGb + " GB");
            for (int i = 0; i < r.Entries.Count; i++)
                Logger.Line(r.Entries[i].Name + " = " + r.Entries[i].Mb + " MB");

            return r;
        }

        private static void Flag(SpaceReport r, string name, bool reclaimable, bool safe, string note)
        {
            for (int i = 0; i < r.Entries.Count; i++)
            {
                if (r.Entries[i].Name != name) continue;
                r.Entries[i].Reclaimable = reclaimable;
                r.Entries[i].Safe = safe;
                r.Entries[i].Note = note;
                return;
            }
        }

        private static string ParseComponentStore(string output)
        {
            if (string.IsNullOrEmpty(output)) return "";
            string[] lines = output.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string s = lines[i].Trim();
                if (s.StartsWith("Actual Size of Component Store", StringComparison.OrdinalIgnoreCase))
                {
                    int colon = s.IndexOf(':');
                    if (colon > 0) return s.Substring(colon + 1).Trim();
                }
            }
            return "";
        }

        private static long ParseGbToBytes(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            StringBuilder num = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsDigit(c) || c == '.' || c == ',') num.Append(c == ',' ? '.' : c);
                else if (num.Length > 0) break;
            }
            double gb;
            if (double.TryParse(num.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out gb))
                return (long)(gb * 1024 * 1024 * 1024);
            return -1;
        }

        private static Dictionary<string, long> Measure(string[] targets)
        {
            Dictionary<string, long> map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

            StringBuilder script = new StringBuilder();
            script.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
            script.AppendLine("function Size($p) {");
            script.AppendLine("  $p = [Environment]::ExpandEnvironmentVariables($p)");
            script.AppendLine("  if (-not (Test-Path -LiteralPath $p)) { return -1 }");
            script.AppendLine("  try {");
            script.AppendLine("    $item = Get-Item -LiteralPath $p -Force -ErrorAction Stop");
            script.AppendLine("    if (-not $item.PSIsContainer) { return $item.Length }");
            script.AppendLine("    $s = (Get-ChildItem -LiteralPath $p -Recurse -Force -ErrorAction SilentlyContinue |");
            script.AppendLine("          Measure-Object -Property Length -Sum).Sum");
            script.AppendLine("    if ($s) { return [int64]$s } else { return 0 }");
            script.AppendLine("  } catch { return -1 }");
            script.AppendLine("}");
            for (int i = 0; i < targets.Length; i++)
            {
                string[] parts = targets[i].Split('|');
                script.AppendLine("Write-Output ('" + parts[0].Replace("'", "''") + "|' + (Size '" +
                                  parts[1].Replace("'", "''") + "'))");
            }

            ShellResult r = Shell.Ps(script.ToString());
            string[] lines = r.StdOut.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                int bar = line.LastIndexOf('|');
                if (bar <= 0) continue;
                string name = line.Substring(0, bar);
                long bytes;
                if (long.TryParse(line.Substring(bar + 1).Trim(), out bytes)) map[name] = bytes;
            }
            return map;
        }

        // ------------------------------------------------------------- reclaim

        public sealed class ReclaimResult
        {
            public long FreedBytes;
            public List<string> Steps = new List<string>();

            public double FreedGb { get { return Math.Round(FreedBytes / 1024.0 / 1024.0 / 1024.0, 2); } }

            public void Add(string what, long bytes)
            {
                Steps.Add(what + "  (" + Math.Round(bytes / 1024.0 / 1024.0, 0) + " MB)");
                if (bytes > 0) FreedBytes += bytes;
                Logger.Ok("reclaim " + what + " " + bytes + " bytes");
            }

            public void Note(string what)
            {
                Steps.Add(what);
                Logger.Ok("reclaim " + what);
            }
        }

        private static long SizeOf(string path)
        {
            try
            {
                string p = Environment.ExpandEnvironmentVariables(path);
                if (File.Exists(p)) return new FileInfo(p).Length;
                if (!Directory.Exists(p)) return 0;
                long total = 0;
                string[] files = Directory.GetFiles(p, "*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    try { total += new FileInfo(files[i]).Length; } catch { }
                }
                return total;
            }
            catch { return 0; }
        }

        private static long PurgeFolder(string path, Action<string> progress)
        {
            string p = Environment.ExpandEnvironmentVariables(path);
            if (!Directory.Exists(p)) return 0;
            long before = SizeOf(p);

            try
            {
                string[] dirs = Directory.GetDirectories(p);
                for (int i = 0; i < dirs.Length; i++)
                {
                    try { Directory.Delete(dirs[i], true); }
                    catch
                    {
                        // in use: fall back to emptying it so the bulk still goes
                        try
                        {
                            string[] inner = Directory.GetFiles(dirs[i], "*", SearchOption.AllDirectories);
                            for (int j = 0; j < inner.Length; j++) { try { File.Delete(inner[j]); } catch { } }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            try
            {
                string[] files = Directory.GetFiles(p);
                for (int i = 0; i < files.Length; i++)
                {
                    try { File.Delete(files[i]); } catch { }
                }
            }
            catch { }

            long after = SizeOf(p);
            long freed = before - after;
            if (progress != null) progress(path);
            return freed < 0 ? 0 : freed;
        }

        public static ReclaimResult ReclaimSafe(Action<string> progress)
        {
            ReclaimResult r = new ReclaimResult();

            if (progress != null) progress("user temp");
            r.Add("user temp", PurgeFolder("%TEMP%", progress));

            if (progress != null) progress("windows temp");
            r.Add("windows temp", PurgeFolder(@"C:\Windows\Temp", progress));

            if (progress != null) progress("prefetch");
            r.Add("prefetch", PurgeFolder(@"C:\Windows\Prefetch", progress));

            if (progress != null) progress("thumbnail cache");
            r.Add("thumbnail cache", PurgeFolder(@"%LOCALAPPDATA%\Microsoft\Windows\Explorer", progress));

            if (progress != null) progress("crash dumps");
            long dumps = 0;
            dumps += PurgeFolder(@"C:\Windows\Minidump", progress);
            try { if (File.Exists(@"C:\Windows\MEMORY.DMP")) { long s = new FileInfo(@"C:\Windows\MEMORY.DMP").Length; File.Delete(@"C:\Windows\MEMORY.DMP"); dumps += s; } }
            catch { }
            r.Add("crash dumps", dumps);

            if (progress != null) progress("error reporting queue");
            r.Add("error reporting queue", PurgeFolder(@"C:\ProgramData\Microsoft\Windows\WER\ReportQueue", progress) +
                                          PurgeFolder(@"C:\ProgramData\Microsoft\Windows\WER\ReportArchive", progress));

            if (progress != null) progress("cbs logs");
            r.Add("cbs logs", PurgeFolder(@"C:\Windows\Logs\CBS", progress));

            if (progress != null) progress("delivery optimization cache");
            long doBefore = SizeOf(@"C:\Windows\SoftwareDistribution\DeliveryOptimization");
            Shell.Ps("try { Delete-DeliveryOptimizationCache -Force -ErrorAction Stop } catch { }");
            long doAfter = SizeOf(@"C:\Windows\SoftwareDistribution\DeliveryOptimization");
            r.Add("delivery optimization cache", Math.Max(0, doBefore - doAfter));

            return r;
        }

        public static ReclaimResult ReclaimDeep(Action<string> progress)
        {
            ReclaimResult r = new ReclaimResult();

            if (progress != null) progress("stopping update services");
            Shell.Sc("stop wuauserv");
            Shell.Sc("stop bits");
            Shell.Sc("stop DoSvc");
            System.Threading.Thread.Sleep(1200);

            if (progress != null) progress("windows update downloads");
            r.Add("windows update downloads", PurgeFolder(@"C:\Windows\SoftwareDistribution\Download", progress));

            if (progress != null) progress("restarting update services");
            Shell.Sc("start wuauserv");
            Shell.Sc("start bits");

            if (progress != null) progress("windows.old");
            r.Add("windows.old", PurgeFolder(@"C:\Windows.old", progress));

            if (progress != null) progress("service pack backups");
            Shell.Cmd("dism /online /cleanup-image /spsuperseded");

            if (progress != null) progress("component store compaction - minutes, not seconds");
            ShellResult dism = Shell.Cmd("dism /online /cleanup-image /startcomponentcleanup /resetbase");
            Logger.Line(dism.StdOut);
            // WinSxS size cannot be re-measured cheaply here; report the step, not a fake number
            r.Note("component store compaction (measure again to see the delta)");

            Logger.Ok("deep reclaim finished");
            return r;
        }

        /// <summary>NTFS compact mode. Saves 1.5-3 GB on a normal install at a small decompression cost.</summary>
        public static bool CompactOs(bool enable)
        {
            ShellResult r = Shell.Cmd(enable ? "compact /compactos:always" : "compact /compactos:never");
            Logger.Ok("compactos " + (enable ? "on" : "off") + " exit " + r.ExitCode);
            return r.Ok;
        }

        public static string CompactOsState()
        {
            ShellResult r = Shell.Cmd("compact /compactos:query");
            string s = r.Trimmed;
            if (s.IndexOf("not in Compact OS mode", StringComparison.OrdinalIgnoreCase) >= 0) return "off";
            if (s.IndexOf("in Compact OS mode", StringComparison.OrdinalIgnoreCase) >= 0) return "on";
            if (s.IndexOf("denied", StringComparison.OrdinalIgnoreCase) >= 0 ||
                s.IndexOf("elevat", StringComparison.OrdinalIgnoreCase) >= 0) return "needs admin";
            return "unknown";
        }

        /// <summary>Removes provisioned packages for all users, not just the current one.</summary>
        public static int RemoveProvisionedBloat(Action<string> progress)
        {
            string[] names = new string[]
            {
                "Microsoft.BingWeather", "Microsoft.BingNews", "Microsoft.GetHelp",
                "Microsoft.Getstarted", "Microsoft.MicrosoftOfficeHub", "Microsoft.MicrosoftSolitaireCollection",
                "Microsoft.MixedReality.Portal", "Microsoft.OneConnect", "Microsoft.People",
                "Microsoft.SkypeApp", "Microsoft.WindowsFeedbackHub", "Microsoft.YourPhone",
                "Microsoft.Microsoft3DViewer", "Microsoft.Print3D", "Microsoft.MicrosoftStickyNotes",
                "Microsoft.Todos", "Microsoft.PowerAutomateDesktop", "Microsoft.WindowsMaps",
                "MicrosoftTeams", "MSTeams", "Clipchamp.Clipchamp", "Microsoft.WindowsAlarms",
                "Microsoft.WindowsSoundRecorder", "Microsoft.MicrosoftJournal",
                "Microsoft.ZuneMusic", "Microsoft.ZuneVideo", "Microsoft.549981C3F5F10"
            };

            StringBuilder list = new StringBuilder();
            for (int i = 0; i < names.Length; i++)
            {
                if (i > 0) list.Append(',');
                list.Append("'" + names[i] + "'");
            }

            if (progress != null) progress("removing provisioned packages");

            string script =
                "$names = @(" + list + ")\r\n" +
                "$removed = 0\r\n" +
                "foreach ($n in $names) {\r\n" +
                "  try {\r\n" +
                "    Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue |\r\n" +
                "      Where-Object { $_.DisplayName -eq $n } |\r\n" +
                "      ForEach-Object { Remove-AppxProvisionedPackage -Online -PackageName $_.PackageName -ErrorAction SilentlyContinue | Out-Null; $removed++ }\r\n" +
                "  } catch { }\r\n" +
                "  try {\r\n" +
                "    Get-AppxPackage -AllUsers -Name $n -ErrorAction SilentlyContinue |\r\n" +
                "      ForEach-Object { Remove-AppxPackage -AllUsers -Package $_.PackageName -ErrorAction SilentlyContinue; $removed++ }\r\n" +
                "  } catch { }\r\n" +
                "}\r\n" +
                "Write-Output $removed\r\n";

            ShellResult r = Shell.Ps(script);
            int n;
            int.TryParse(r.Trimmed, out n);
            Logger.Ok("provisioned packages removed: " + n);
            return n;
        }

        /// <summary>Uninstalls OneDrive for the machine and the current user.</summary>
        public static bool RemoveOneDrive()
        {
            string[] paths = new string[]
            {
                @"C:\Program Files\Microsoft OneDrive\OneDriveSetup.exe",
                @"C:\Program Files (x86)\Microsoft OneDrive\OneDriveSetup.exe",
                @"C:\Windows\SysWOW64\OneDriveSetup.exe",
                @"C:\Windows\System32\OneDriveSetup.exe"
            };
            bool ran = false;
            for (int i = 0; i < paths.Length; i++)
            {
                if (!File.Exists(paths[i])) continue;
                Shell.Run(paths[i], "/uninstall", 120000);
                ran = true;
            }
            Shell.Cmd("taskkill /f /im OneDrive.exe");
            Logger.Ok("onedrive uninstall " + (ran ? "run" : "no setup binary found"));
            return ran;
        }

        /// <summary>Trims the System Restore allocation so it stops eating a percentage of the disk.</summary>
        public static void LimitRestorePoints(int percent)
        {
            Shell.Cmd("vssadmin resize shadowstorage /for=C: /on=C: /maxsize=" + percent + "%");
            Logger.Ok("restore allocation capped at " + percent + "%");
        }
    }
}
