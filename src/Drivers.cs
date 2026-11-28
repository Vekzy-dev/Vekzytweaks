using System;
using System.Collections.Generic;
using System.Management;

namespace VekzyTweaks
{
    /// <summary>A device Windows says isn't working (no driver, failed to start...).</summary>
    public sealed class DeviceProblem
    {
        public string Name = "";
        public string Class = "";
        public string InstanceId = "";
        public int Code;

        public string Reason
        {
            get
            {
                switch (Code)
                {
                    case 1: case 18: case 28: case 31: case 39: case 41: case 52: return "no working driver";
                    case 10: return "failed to start";
                    case 22: return "disabled";
                    case 43: return "stopped after reporting a problem";
                    case 45: return "not plugged in";
                    default: return "problem code " + Code;
                }
            }
        }
    }

    /// <summary>One driver Windows Update has for this PC.</summary>
    public sealed class DriverUpdate
    {
        public string Title = "";
        public string Class = "";
        public string Manufacturer = "";
        public string Model = "";
        public double SizeMb;
        internal object Raw;            // the IUpdate COM object
    }

    public sealed class DriverInstallResult
    {
        public int Installed, Failed;
        public bool RebootNeeded;
        public List<string> Lines = new List<string>();
    }

    public sealed class GpuDriverInfo
    {
        public string Name = "";
        public string Version = "";
        public string Vendor = "";      // nvidia | amd | intel | ""
        public bool NoDriver;           // running on Microsoft Basic Display Adapter
    }

    /// <summary>
    /// Finds and installs the drivers this PC is missing or has out of date, for
    /// every kind of hardware, through the Windows Update driver catalogue. That's
    /// the same source Device Manager's "Search automatically" uses: every package
    /// in it is signed by Microsoft and matched to the exact hardware ID, so it
    /// can't install the wrong driver the way random "driver updater" sites do.
    /// </summary>
    public static class Drivers
    {
        private const string PWU = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        private const string PServices = @"SYSTEM\CurrentControlSet\Services";

        // ------------------------------------------------------------ inspection

        /// <summary>Every device with a problem, from Device Manager's point of view.</summary>
        public static List<DeviceProblem> Problems()
        {
            List<DeviceProblem> list = new List<DeviceProblem>();
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT Name, PNPClass, PNPDeviceID, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        DeviceProblem p = new DeviceProblem();
                        p.Name = Convert.ToString(o["Name"] ?? "");
                        p.Class = Convert.ToString(o["PNPClass"] ?? "");
                        p.InstanceId = Convert.ToString(o["PNPDeviceID"] ?? "");
                        p.Code = Convert.ToInt32(o["ConfigManagerErrorCode"] ?? 0);
                        if (p.Name.Length == 0) p.Name = p.InstanceId;
                        // 45 = unplugged, 22 = disabled on purpose (HPET, speaker...
                        // a common tweak). Neither is a missing driver.
                        if (p.Code == 45 || p.Code == 22) continue;
                        list.Add(p);
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("device problem scan: " + ex.Message); }
            return list;
        }

        /// <summary>The graphics cards, and whether any of them is stuck on the basic driver.</summary>
        public static List<GpuDriverInfo> Gpus()
        {
            List<GpuDriverInfo> list = new List<GpuDriverInfo>();
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT Name, DriverVersion, PNPDeviceID FROM Win32_VideoController"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        GpuDriverInfo g = new GpuDriverInfo();
                        g.Name = Convert.ToString(o["Name"] ?? "");
                        g.Version = Convert.ToString(o["DriverVersion"] ?? "");
                        string id = Convert.ToString(o["PNPDeviceID"] ?? "").ToUpperInvariant();
                        if (id.Contains("VEN_10DE")) g.Vendor = "nvidia";
                        else if (id.Contains("VEN_1002") || id.Contains("VEN_1022")) g.Vendor = "amd";
                        else if (id.Contains("VEN_8086")) g.Vendor = "intel";
                        g.NoDriver = g.Name.IndexOf("Basic Display", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     g.Name.IndexOf("Basic Render", StringComparison.OrdinalIgnoreCase) >= 0;
                        // virtual screens (remote desktop tools, capture drivers) aren't GPUs
                        if (id.StartsWith("ROOT\\", StringComparison.Ordinal) || id.StartsWith("SWD\\", StringComparison.Ordinal)) continue;
                        list.Add(g);
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("gpu scan: " + ex.Message); }
            return list;
        }

        /// <summary>
        /// The vendor's own driver page. Windows Update usually has a GPU driver, but
        /// the vendor's is newer, so for gaming that's the one you want.
        /// </summary>
        public static string VendorPage(string vendor)
        {
            switch (vendor)
            {
                case "nvidia": return "https://www.nvidia.com/en-us/drivers/";
                case "amd": return "https://www.amd.com/en/support/download/drivers.html";
                case "intel": return "https://www.intel.com/content/www/us/en/support/intel-driver-support-assistant.html";
                default: return "";
            }
        }

        // ------------------------------------------------- windows update session

        private static dynamic _session;

        private static dynamic Session()
        {
            if (_session == null)
            {
                Type t = Type.GetTypeFromProgID("Microsoft.Update.Session");
                if (t == null) throw new InvalidOperationException("Windows Update isn't available on this PC");
                _session = Activator.CreateInstance(t);
                _session.ClientApplicationID = "VekzyTweaks";
            }
            return _session;
        }

        /// <summary>
        /// Asks Windows Update for every driver this PC doesn't have yet. Works even
        /// with the app's own "keep drivers off Windows Update" or "disable updates"
        /// tweaks switched on: those are lifted for the duration and put back after.
        /// </summary>
        public static List<DriverUpdate> Search(Action<string> progress)
        {
            List<DriverUpdate> list = new List<DriverUpdate>();
            using (new UpdateStackOpen())
            {
                if (progress != null) progress("Asking Windows Update which drivers fit this PC...");
                dynamic searcher = Session().CreateUpdateSearcher();
                searcher.ServerSelection = 2;   // ssWindowsUpdate: straight to Microsoft, not a company WSUS
                searcher.Online = true;
                dynamic result = searcher.Search("IsInstalled=0 and Type='Driver' and IsHidden=0");

                int n = result.Updates.Count;
                for (int i = 0; i < n; i++)
                {
                    dynamic u = result.Updates.Item(i);
                    DriverUpdate d = new DriverUpdate();
                    d.Raw = u;
                    d.Title = Str(delegate { return u.Title; });
                    d.Class = Str(delegate { return u.DriverClass; });
                    d.Manufacturer = Str(delegate { return u.DriverManufacturer; });
                    d.Model = Str(delegate { return u.DriverModel; });
                    try { d.SizeMb = Math.Round((double)(decimal)u.MaxDownloadSize / 1048576.0, 1); } catch { }
                    list.Add(d);
                }
            }
            Logger.Ok("driver search: " + list.Count + " available");
            return list;
        }

        /// <summary>Downloads and installs the given drivers, then asks Windows to re-detect hardware.</summary>
        public static DriverInstallResult Install(List<DriverUpdate> drivers, Action<string> progress)
        {
            DriverInstallResult res = new DriverInstallResult();
            if (drivers == null || drivers.Count == 0) return res;

            using (new UpdateStackOpen())
            {
                dynamic coll = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.UpdateColl"));
                foreach (DriverUpdate d in drivers)
                {
                    dynamic u = d.Raw;
                    try { if (!(bool)u.EulaAccepted) u.AcceptEula(); } catch { }
                    coll.Add(u);
                }

                if (progress != null) progress("Downloading " + drivers.Count + " drivers...");
                dynamic dl = Session().CreateUpdateDownloader();
                dl.Updates = coll;
                dl.Download();

                if (progress != null) progress("Installing drivers. The screen may flicker while the graphics driver swaps...");
                dynamic inst = Session().CreateUpdateInstaller();
                inst.Updates = coll;
                dynamic ir = inst.Install();
                try { res.RebootNeeded = (bool)ir.RebootRequired; } catch { }

                for (int i = 0; i < drivers.Count; i++)
                {
                    int code = 0;
                    try { code = (int)ir.GetUpdateResult(i).ResultCode; } catch { }
                    bool ok = code == 2 || code == 3;   // orcSucceeded, orcSucceededWithErrors
                    if (ok) res.Installed++; else res.Failed++;
                    res.Lines.Add((ok ? "installed  " : "failed     ") + drivers[i].Title);
                    Logger.Line("driver " + (ok ? "ok " : "FAIL ") + drivers[i].Title + " (result " + code + ")");
                }
            }

            if (progress != null) progress("Re-detecting hardware...");
            Shell.Cmd("pnputil /scan-devices");
            Logger.Ok("drivers installed " + res.Installed + ", failed " + res.Failed);
            return res;
        }

        private static string Str(Func<object> get)
        {
            try { object o = get(); return o == null ? "" : o.ToString(); }
            catch { return ""; }
        }

        /// <summary>
        /// Temporarily undoes anything that would stop Windows Update finding or
        /// installing drivers (the services being disabled, the driver-exclusion
        /// policy), and puts every bit of it back exactly as it was on Dispose.
        /// </summary>
        private sealed class UpdateStackOpen : IDisposable
        {
            private readonly Dictionary<string, int> _services = new Dictionary<string, int>();
            private readonly string _policySnap;

            public UpdateStackOpen()
            {
                foreach (string svc in new string[] { "wuauserv", "BITS", "DoSvc" })
                {
                    int start = Reg.GetDword("HKLM", PServices + "\\" + svc, "Start", -1);
                    if (start != 4) continue;
                    _services[svc] = start;
                    Shell.Sc("config " + svc + " start= demand");
                }

                _policySnap = null;
                if (Reg.GetDword("HKLM", PWU, "ExcludeWUDriversInQualityUpdate", 0) != 0)
                {
                    try
                    {
                        string snap = Reg.Snapshot("HKLM", PWU, "ExcludeWUDriversInQualityUpdate");
                        Reg.SetDword("HKLM", PWU, "ExcludeWUDriversInQualityUpdate", 0);
                        _policySnap = snap;
                    }
                    catch (Exception ex) { Logger.Warn("could not lift the driver-exclusion policy: " + ex.Message); }
                }

                Shell.Sc("start wuauserv");
            }

            public void Dispose()
            {
                if (_policySnap != null)
                    try { Reg.Restore("HKLM", PWU, "ExcludeWUDriversInQualityUpdate", _policySnap); } catch { }
                foreach (KeyValuePair<string, int> kv in _services)
                {
                    Shell.Sc("stop " + kv.Key);
                    Shell.Sc("config " + kv.Key + " start= disabled");
                }
            }
        }
    }
}
