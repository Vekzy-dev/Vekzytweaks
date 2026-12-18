using System;
using System.Collections.Generic;
using System.Management;

namespace VekzyTweaks
{
    public sealed class GpuInfo
    {
        public string Name = "";
        public string Driver = "";
        public string PnpId = "";
        public ulong VramBytes;
        public string Vendor = "unknown"; // nvidia | amd | intel | unknown
        public bool HasNvidiaSmi;
    }

    public sealed class RamStick
    {
        public ulong CapacityBytes;
        public int Speed;
        public int ConfiguredSpeed;
        public string Manufacturer = "";
        public string PartNumber = "";
        public string Slot = "";
    }

    public sealed class HardwareProfile
    {
        public string CpuName = "";
        public string CpuVendor = "";
        public int CpuCores;
        public int CpuThreads;
        public int CpuMaxMhz;
        public int CpuL2Kb;
        public int CpuL3Kb;

        public List<GpuInfo> Gpus = new List<GpuInfo>();
        public List<RamStick> Ram = new List<RamStick>();

        public string OsCaption = "";
        public string OsVersion = "";
        public string OsBuild = "";
        public string BoardVendor = "";
        public string BoardProduct = "";
        public string Chassis = "";
        public string DiskModel = "";
        public string DiskMedia = "";

        public ulong TotalRamBytes;
        public bool IsLaptop;

        public double TotalRamGb { get { return Math.Round(TotalRamBytes / 1024.0 / 1024.0 / 1024.0, 1); } }

        public GpuInfo PrimaryGpu
        {
            get
            {
                GpuInfo best = null;
                for (int i = 0; i < Gpus.Count; i++)
                {
                    if (Gpus[i].Vendor == "nvidia") return Gpus[i];
                    if (best == null || Gpus[i].VramBytes > best.VramBytes) best = Gpus[i];
                }
                return best;
            }
        }

        public bool HasDiscreteGpu
        {
            get
            {
                GpuInfo g = PrimaryGpu;
                return g != null && (g.Vendor == "nvidia" || g.Vendor == "amd");
            }
        }
    }

    public static class Hardware
    {
        public static HardwareProfile Scan()
        {
            HardwareProfile h = new HardwareProfile();

            // CPU
            TryQuery("SELECT Name,Manufacturer,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed,L2CacheSize,L3CacheSize FROM Win32_Processor",
                delegate(ManagementObject o)
                {
                    h.CpuName = Str(o, "Name");
                    h.CpuVendor = Str(o, "Manufacturer");
                    h.CpuCores = Int(o, "NumberOfCores");
                    h.CpuThreads = Int(o, "NumberOfLogicalProcessors");
                    h.CpuMaxMhz = Int(o, "MaxClockSpeed");
                    h.CpuL2Kb = Int(o, "L2CacheSize");
                    h.CpuL3Kb = Int(o, "L3CacheSize");
                });

            // GPU
            TryQuery("SELECT Name,DriverVersion,PNPDeviceID,AdapterRAM FROM Win32_VideoController",
                delegate(ManagementObject o)
                {
                    GpuInfo g = new GpuInfo();
                    g.Name = Str(o, "Name");
                    g.Driver = Str(o, "DriverVersion");
                    g.PnpId = Str(o, "PNPDeviceID");
                    try { g.VramBytes = (ulong)Convert.ToInt64(o["AdapterRAM"] ?? 0); } catch { }
                    g.Vendor = VendorOf(g.Name, g.PnpId);
                    g.HasNvidiaSmi = false;
                    h.Gpus.Add(g);
                });

            // RAM sticks
            TryQuery("SELECT Capacity,Speed,ConfiguredClockSpeed,Manufacturer,PartNumber,DeviceLocator FROM Win32_PhysicalMemory",
                delegate(ManagementObject o)
                {
                    RamStick s = new RamStick();
                    try { s.CapacityBytes = (ulong)Convert.ToInt64(o["Capacity"] ?? 0); } catch { }
                    s.Speed = Int(o, "Speed");
                    s.ConfiguredSpeed = Int(o, "ConfiguredClockSpeed");
                    s.Manufacturer = Str(o, "Manufacturer");
                    s.PartNumber = Str(o, "PartNumber");
                    s.Slot = Str(o, "DeviceLocator");
                    h.Ram.Add(s);
                });

            // OS
            TryQuery("SELECT Caption,Version,BuildNumber FROM Win32_OperatingSystem",
                delegate(ManagementObject o)
                {
                    h.OsCaption = Str(o, "Caption");
                    h.OsVersion = Str(o, "Version");
                    h.OsBuild = Str(o, "BuildNumber");
                });

            // Board / chassis
            TryQuery("SELECT Manufacturer,Product FROM Win32_BaseBoard",
                delegate(ManagementObject o)
                {
                    h.BoardVendor = Str(o, "Manufacturer");
                    h.BoardProduct = Str(o, "Product");
                });

            TryQuery("SELECT ChassisTypes FROM Win32_SystemEnclosure",
                delegate(ManagementObject o)
                {
                    try
                    {
                        ushort[] t = (ushort[])o["ChassisTypes"];
                        if (t != null && t.Length > 0)
                        {
                            int v = t[0];
                            // 8,9,10,11,12,14,18,21,30,31,32 are portable chassis codes
                            h.IsLaptop = (v == 8 || v == 9 || v == 10 || v == 11 || v == 12 ||
                                          v == 14 || v == 18 || v == 21 || v == 30 || v == 31 || v == 32);
                            h.Chassis = "type " + v;
                        }
                    }
                    catch { }
                });

            // Primary disk
            TryQuery("SELECT Model,MediaType FROM Win32_DiskDrive",
                delegate(ManagementObject o)
                {
                    string model = Str(o, "Model");
                    if (h.DiskModel.Length == 0)
                    {
                        h.DiskModel = model;
                        h.DiskMedia = Str(o, "MediaType");
                    }
                });

            Memory.Snapshot mem = Memory.Read();
            h.TotalRamBytes = mem.TotalPhysBytes;

            // nvidia-smi presence is the only reliable signal that NVAPI is usable
            for (int i = 0; i < h.Gpus.Count; i++)
            {
                if (h.Gpus[i].Vendor == "nvidia")
                {
                    ShellResult r = Shell.Run("nvidia-smi.exe", "--query-gpu=name --format=csv,noheader", 15000);
                    h.Gpus[i].HasNvidiaSmi = r.Ok && r.Trimmed.Length > 0;
                }
            }

            Logger.Section("hardware scan");
            Logger.Line("CPU  " + h.CpuName + "  " + h.CpuCores + "C/" + h.CpuThreads + "T  " + h.CpuMaxMhz + " MHz");
            for (int i = 0; i < h.Gpus.Count; i++)
                Logger.Line("GPU  " + h.Gpus[i].Name + "  " + h.Gpus[i].Vendor + "  smi=" + h.Gpus[i].HasNvidiaSmi);
            for (int i = 0; i < h.Ram.Count; i++)
                Logger.Line("RAM  " + (h.Ram[i].CapacityBytes / 1024 / 1024 / 1024) + "GB  " +
                            h.Ram[i].ConfiguredSpeed + " MT/s  " + h.Ram[i].Slot);
            Logger.Line("OS   " + h.OsCaption + "  build " + h.OsBuild);
            Logger.Line("BRD  " + h.BoardVendor + " " + h.BoardProduct);

            return h;
        }

        private static string VendorOf(string name, string pnp)
        {
            string s = (name ?? "") + " " + (pnp ?? "");
            s = s.ToUpperInvariant();
            if (s.IndexOf("NVIDIA") >= 0 || s.IndexOf("VEN_10DE") >= 0) return "nvidia";
            if (s.IndexOf("RADEON") >= 0 || s.IndexOf("AMD") >= 0 || s.IndexOf("VEN_1002") >= 0) return "amd";
            if (s.IndexOf("INTEL") >= 0 || s.IndexOf("VEN_8086") >= 0) return "intel";
            return "unknown";
        }

        private static void TryQuery(string wql, Action<ManagementObject> handler)
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(wql))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject o in col)
                    {
                        try { handler(o); }
                        catch { }
                        finally { try { o.Dispose(); } catch { } }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("wmi: " + ex.Message);
            }
        }

        private static string Str(ManagementObject o, string prop)
        {
            try
            {
                object v = o[prop];
                return v == null ? "" : v.ToString().Trim();
            }
            catch { return ""; }
        }

        private static int Int(ManagementObject o, string prop)
        {
            try
            {
                object v = o[prop];
                return v == null ? 0 : Convert.ToInt32(v);
            }
            catch { return 0; }
        }
    }
}
