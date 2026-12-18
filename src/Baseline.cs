using System;
using System.Diagnostics;
using System.Globalization;
using System.ServiceProcess;

namespace VekzyTweaks
{
    /// <summary>
    /// Reads whether this copy of Windows is activated. Read-only: it asks
    /// Windows' own licensing service and changes nothing.
    /// </summary>
    public static class Activation
    {
        // the application id every Windows edition's licence is filed under
        private const string WindowsAppId = "55c92734-d682-4d71-983e-d6ec3f16059f";

        /// <summary>1 = activated, 0 = not activated, -1 = couldn't tell.</summary>
        public static int Status()
        {
            try
            {
                using (System.Management.ManagementObjectSearcher q = new System.Management.ManagementObjectSearcher(
                    "SELECT LicenseStatus FROM SoftwareLicensingProduct WHERE ApplicationID = '" + WindowsAppId +
                    "' AND PartialProductKey IS NOT NULL"))
                {
                    int best = 0;
                    foreach (System.Management.ManagementObject o in q.Get())
                        using (o)
                            if (Convert.ToInt32(o["LicenseStatus"]) == 1) best = 1;
                    return best;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("activation status: " + ex.Message);
                return -1;
            }
        }
    }

    /// <summary>A few numbers that say how much is running in the background.</summary>
    public sealed class SystemCounts
    {
        public int Services = -1;       // services currently running
        public int Startup = -1;        // apps set to start with Windows
        public int Processes = -1;
        public DateTime When = DateTime.Now;
    }

    /// <summary>
    /// The "since you started" numbers on the dashboard. The first time the app
    /// runs it writes down how many services, startup apps and processes there
    /// are, and from then on the dashboard shows today's numbers next to those.
    /// Real counts, measured the same way both times, nothing estimated.
    /// </summary>
    public static class Baseline
    {
        public static SystemCounts Measure()
        {
            SystemCounts c = new SystemCounts();
            try
            {
                int running = 0;
                foreach (ServiceController s in ServiceController.GetServices())
                {
                    try { if (s.Status == ServiceControllerStatus.Running) running++; }
                    catch { }
                    finally { s.Dispose(); }
                }
                c.Services = running;
            }
            catch (Exception ex) { Logger.Warn("baseline services: " + ex.Message); }

            try
            {
                int on = 0;
                foreach (StartupEntry e in Startup.Scan()) if (e.Enabled) on++;
                c.Startup = on;
            }
            catch (Exception ex) { Logger.Warn("baseline startup: " + ex.Message); }

            try
            {
                Process[] all = Process.GetProcesses();
                c.Processes = all.Length;
                foreach (Process p in all) p.Dispose();
            }
            catch (Exception ex) { Logger.Warn("baseline processes: " + ex.Message); }
            return c;
        }

        /// <summary>The first-run numbers, or null if none were saved yet.</summary>
        public static SystemCounts Saved()
        {
            string when = State.Get("base.when", "");
            if (when.Length == 0) return null;
            SystemCounts c = new SystemCounts();
            c.Services = Int(State.Get("base.services", "-1"));
            c.Startup = Int(State.Get("base.startup", "-1"));
            c.Processes = Int(State.Get("base.procs", "-1"));
            DateTime d;
            if (DateTime.TryParse(when, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out d)) c.When = d;
            return c;
        }

        public static void Save(SystemCounts c)
        {
            State.Set("base.services", c.Services.ToString(CultureInfo.InvariantCulture));
            State.Set("base.startup", c.Startup.ToString(CultureInfo.InvariantCulture));
            State.Set("base.procs", c.Processes.ToString(CultureInfo.InvariantCulture));
            State.Set("base.when", c.When.ToString("o", CultureInfo.InvariantCulture));
            State.Save();
        }

        public static void Reset()
        {
            State.Remove("base.when");
            State.Save();
        }

        private static int Int(string s)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : -1;
        }
    }
}
