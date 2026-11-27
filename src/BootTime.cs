using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;

namespace VekzyTweaks
{
    public sealed class BootSample
    {
        public DateTime When;
        public double BootSeconds;
        public double MainPathSeconds;
        public int StartupApps;
        public bool Degraded;

        public string WhenText
        {
            get { return When == DateTime.MinValue ? "unknown" : When.ToString("yyyy-MM-dd HH:mm"); }
        }
    }

    public sealed class SlowItem
    {
        public string Kind = "";     // app / service / driver / background
        public string Name = "";
        public double Seconds;
        public string Detail = "";
    }

    public sealed class BootReport
    {
        public bool LogEnabled;
        public DateTime LastBoot = DateTime.MinValue;
        public TimeSpan Uptime;
        public bool FastStartup;
        public bool Hiberfil;
        public List<BootSample> Samples = new List<BootSample>();
        public List<SlowItem> Slow = new List<SlowItem>();
        public string Error = "";

        public BootSample Latest
        {
            get { return Samples.Count == 0 ? null : Samples[0]; }
        }

        public double LastSeconds
        {
            get { return Latest == null ? 0 : Latest.BootSeconds; }
        }

        public double AverageSeconds
        {
            get
            {
                if (Samples.Count == 0) return 0;
                double sum = 0;
                for (int i = 0; i < Samples.Count; i++) sum += Samples[i].BootSeconds;
                return Math.Round(sum / Samples.Count, 1);
            }
        }

        public double BestSeconds
        {
            get
            {
                if (Samples.Count == 0) return 0;
                double best = double.MaxValue;
                for (int i = 0; i < Samples.Count; i++)
                    if (Samples[i].BootSeconds > 0 && Samples[i].BootSeconds < best) best = Samples[i].BootSeconds;
                return best == double.MaxValue ? 0 : best;
            }
        }

        public double WorstSeconds
        {
            get
            {
                double worst = 0;
                for (int i = 0; i < Samples.Count; i++)
                    if (Samples[i].BootSeconds > worst) worst = Samples[i].BootSeconds;
                return worst;
            }
        }

        /// <summary>Windows itself calls anything past 30 s a slow boot in this log.</summary>
        public string Verdict
        {
            get
            {
                if (Latest == null) return "no history";
                double s = Latest.BootSeconds;
                if (s <= 0) return "no history";
                if (s < 15) return "fast";
                if (s < 30) return "normal";
                if (s < 60) return "slow";
                return "very slow";
            }
        }
    }

    /// <summary>
    /// Real boot duration, straight out of the diagnostics performance log.
    /// Windows writes event 100 with the measured boot time in milliseconds on
    /// every boot, so this is the OS's own number, not an estimate.
    /// </summary>
    public static class BootTime
    {
        public const string LogName = @"Microsoft-Windows-Diagnostics-Performance/Operational";

        public static BootReport Read()
        {
            BootReport r = new BootReport();
            r.LastBoot = ReadLastBoot();
            if (r.LastBoot != DateTime.MinValue)
                r.Uptime = DateTime.Now - r.LastBoot;

            r.FastStartup = Reg.GetDword("HKLM",
                @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0) == 1;
            r.Hiberfil = System.IO.File.Exists(@"C:\hiberfil.sys");

            ShellResult ps = Shell.Ps(Script());
            if (ps.ExitCode != 0 && ps.StdOut.Length == 0)
            {
                r.Error = ps.StdErr.Length > 0 ? ps.StdErr.Trim() : "powershell exit " + ps.ExitCode;
                Logger.Warn("boot time read failed: " + r.Error);
                return r;
            }

            string[] lines = ps.StdOut.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                string[] f = line.Split('|');
                if (f.Length < 2) continue;

                if (f[0] == "L")
                {
                    r.LogEnabled = f[1] == "True" || f[1] == "1";
                }
                else if (f[0] == "B")
                {
                    BootSample s = new BootSample();
                    s.When = ParseDate(f.Length > 1 ? f[1] : "");
                    s.BootSeconds = Round(ParseMs(f.Length > 2 ? f[2] : ""));
                    s.MainPathSeconds = Round(ParseMs(f.Length > 3 ? f[3] : ""));
                    int apps;
                    if (f.Length > 4 && int.TryParse(f[4], out apps)) s.StartupApps = apps;
                    if (f.Length > 5)
                    {
                        string d = f[5].ToLowerInvariant();
                        s.Degraded = d == "1" || d == "true";
                    }
                    if (s.BootSeconds > 0) r.Samples.Add(s);
                }
                else if (f[0] == "A" || f[0] == "S" || f[0] == "D" || f[0] == "O")
                {
                    SlowItem s = new SlowItem();
                    s.Kind = f[0] == "A" ? "app" : f[0] == "S" ? "service" : f[0] == "D" ? "driver" : "background";
                    s.Name = f.Length > 1 ? f[1].Trim() : "";
                    s.Seconds = Round(ParseMs(f.Length > 2 ? f[2] : ""));
                    s.Detail = f.Length > 3 ? f[3].Trim() : "";
                    if (s.Name.Length > 0 && s.Seconds > 0) r.Slow.Add(s);
                }
            }

            r.Slow.Sort(delegate(SlowItem a, SlowItem b) { return b.Seconds.CompareTo(a.Seconds); });

            Logger.Section("boot time");
            Logger.Line("log enabled: " + r.LogEnabled + ", samples: " + r.Samples.Count +
                        ", last: " + r.LastSeconds + " s, average: " + r.AverageSeconds + " s");
            return r;
        }

        private static string Script()
        {
            return
                "$ErrorActionPreference = 'SilentlyContinue'\r\n" +
                "function Field($e, $names) {\r\n" +
                "  $x = [xml]$e.ToXml()\r\n" +
                "  foreach ($n in $names) {\r\n" +
                "    $d = $x.Event.EventData.Data | Where-Object { $_.Name -eq $n }\r\n" +
                "    if ($d) { $v = [string]$d.'#text'; if ($v) { return $v } }\r\n" +
                "  }\r\n" +
                "  return ''\r\n" +
                "}\r\n" +
                "$log = '" + LogName + "'\r\n" +
                "$meta = Get-WinEvent -ListLog $log -ErrorAction SilentlyContinue\r\n" +
                "if ($meta) { Write-Output ('L|' + $meta.IsEnabled) } else { Write-Output 'L|False' }\r\n" +
                "Get-WinEvent -FilterHashtable @{LogName=$log; Id=100} -MaxEvents 12 -ErrorAction SilentlyContinue | ForEach-Object {\r\n" +
                "  $b = Field $_ @('BootTime')\r\n" +
                "  $m = Field $_ @('MainPathBootTime')\r\n" +
                "  $a = Field $_ @('BootNumStartupApps')\r\n" +
                "  $d = Field $_ @('BootIsDegradation')\r\n" +
                "  Write-Output ('B|' + $_.TimeCreated.ToString('yyyy-MM-dd HH:mm') + '|' + $b + '|' + $m + '|' + $a + '|' + $d)\r\n" +
                "}\r\n" +
                "foreach ($id in @(101,102,103,106)) {\r\n" +
                "  $tag = switch ($id) { 101 {'A'} 102 {'D'} 103 {'S'} 106 {'O'} }\r\n" +
                "  Get-WinEvent -FilterHashtable @{LogName=$log; Id=$id} -MaxEvents 10 -ErrorAction SilentlyContinue | ForEach-Object {\r\n" +
                "    $n = Field $_ @('Name','FriendlyName','FileName')\r\n" +
                "    $t = Field $_ @('TotalTime')\r\n" +
                "    $p = Field $_ @('Path')\r\n" +
                "    Write-Output ($tag + '|' + $n + '|' + $t + '|' + $p)\r\n" +
                "  }\r\n" +
                "}\r\n";
        }

        /// <summary>Turns the diagnostics log on. It is off by default on some builds.</summary>
        public static bool EnableLog(out string message)
        {
            ShellResult r = Shell.Run("wevtutil.exe", "sl \"" + LogName + "\" /e:true", 30000);
            if (r.Ok)
            {
                message = "boot history log enabled - it fills in from the next boot onward";
                Logger.Ok("boot log enabled");
                return true;
            }
            message = "could not enable the log: " + (r.Trimmed.Length > 0 ? r.Trimmed : "exit " + r.ExitCode);
            Logger.Warn("boot log enable failed: " + message);
            return false;
        }

        public static void ClearLog()
        {
            Shell.Run("wevtutil.exe", "cl \"" + LogName + "\"", 30000);
            Logger.Ok("boot log cleared");
        }

        private static DateTime ReadLastBoot()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT LastBootUpTime FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        object v = o["LastBootUpTime"];
                        if (v != null)
                            return ManagementDateTimeConverter.ToDateTime(v.ToString());
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("last boot: " + ex.Message); }

            try
            {
                // TickCount wraps at 24.9 days; anything past that falls back to WMI anyway.
                int ms = Environment.TickCount;
                if (ms > 0) return DateTime.Now.AddMilliseconds(-ms);
            }
            catch { }
            return DateTime.MinValue;
        }

        private static DateTime ParseDate(string text)
        {
            DateTime d;
            if (DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out d)) return d;
            if (DateTime.TryParse(text, out d)) return d;
            return DateTime.MinValue;
        }

        private static double ParseMs(string text)
        {
            double v;
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return v / 1000.0;
            return 0;
        }

        private static double Round(double seconds)
        {
            return Math.Round(seconds, 1);
        }
    }
}
