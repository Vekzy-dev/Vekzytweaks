using System;
using System.Collections.Generic;
using System.Text;

namespace VekzyTweaks
{
    public sealed class TuneDecision
    {
        public string Lever = "";
        public string Detail = "";
        public bool Applied;
        public string Note = "";
    }

    public sealed class TunePlan
    {
        public string Profile = "Balanced";
        public string CpuTier = "";
        public string GpuTier = "";
        public string RamTier = "";
        public List<TuneDecision> Decisions = new List<TuneDecision>();
        public List<string> BiosOnly = new List<string>();
        public List<string> Warnings = new List<string>();
        public int Score;
    }

    /// <summary>
    /// Looks at your hardware, gives it a score, and turns on the tweaks that suit
    /// it. Things only the BIOS can change (XMP, overclocks) get listed for you to
    /// do yourself rather than pretended.
    /// </summary>
    public static class AiTune
    {
        public static TunePlan Analyse(HardwareProfile h)
        {
            TunePlan p = new TunePlan();

            // --- CPU tier
            if (h.CpuThreads >= 24) { p.CpuTier = "HEDT / flagship"; p.Score += 30; }
            else if (h.CpuThreads >= 16) { p.CpuTier = "high-end"; p.Score += 24; }
            else if (h.CpuThreads >= 12) { p.CpuTier = "mainstream performance"; p.Score += 18; }
            else if (h.CpuThreads >= 8) { p.CpuTier = "mainstream"; p.Score += 12; }
            else if (h.CpuThreads >= 4) { p.CpuTier = "budget"; p.Score += 6; }
            else { p.CpuTier = "low-power"; p.Score += 2; }

            if (h.CpuL3Kb >= 32768) p.Score += 8;
            else if (h.CpuL3Kb >= 16384) p.Score += 4;

            // --- GPU tier
            GpuInfo g = h.PrimaryGpu;
            if (g == null) { p.GpuTier = "none detected"; }
            else if (g.Vendor == "nvidia") { p.GpuTier = "NVIDIA " + g.Name; p.Score += 20; }
            else if (g.Vendor == "amd") { p.GpuTier = "AMD " + g.Name; p.Score += 18; }
            else if (g.Vendor == "intel") { p.GpuTier = "Intel " + g.Name; p.Score += 6; }
            else { p.GpuTier = g.Name; }

            if (!h.HasDiscreteGpu)
                p.Warnings.Add("No discrete GPU detected. Frame-rate gains will be limited by the integrated chip.");

            // --- RAM tier
            double ramGb = h.TotalRamGb;
            if (ramGb >= 32) { p.RamTier = "ample (" + ramGb + " GB)"; p.Score += 15; }
            else if (ramGb >= 16) { p.RamTier = "sufficient (" + ramGb + " GB)"; p.Score += 10; }
            else if (ramGb >= 8) { p.RamTier = "tight (" + ramGb + " GB)"; p.Score += 4; }
            else { p.RamTier = "low (" + ramGb + " GB)"; p.Warnings.Add("Under 8 GB installed. Skip the 8 GB memory profile - it assumes headroom."); }

            if (h.Ram.Count == 1 && ramGb >= 16)
                p.Warnings.Add("One memory module installed. Dual-channel would raise bandwidth substantially - that is a hardware change, not a tweak.");

            bool anyXmp = false;
            for (int i = 0; i < h.Ram.Count; i++)
                if (h.Ram[i].ConfiguredSpeed >= 3000) anyXmp = true;
            if (h.Ram.Count > 0 && !anyXmp)
                p.BiosOnly.Add("Memory is running at " + h.Ram[0].ConfiguredSpeed +
                               " MT/s. If the sticks are rated higher, enable XMP/EXPO in BIOS.");

            // --- profile selection
            if (h.IsLaptop)
            {
                p.Profile = "Laptop / thermal-limited";
                p.Warnings.Add("Chassis reports as portable. Aggressive power levers are held back to protect battery and thermals.");
            }
            else if (p.Score >= 60) p.Profile = "Maximum performance";
            else if (p.Score >= 35) p.Profile = "Performance";
            else p.Profile = "Balanced";

            // --- decisions
            Add(p, "Power plan", "Ultimate Performance, no core parking", true, "");
            Add(p, "CPU boost", h.IsLaptop ? "Aggressive boost, battery-safe minimum state"
                                          : "Aggressive boost, minimum state 100%", true,
                h.IsLaptop ? "laptop: minimum state left at 5%" : "");
            Add(p, "Scheduler", "Games MMCSS task at priority 6 / GPU priority 8", true, "");
            Add(p, "GPU scheduling", "Hardware-accelerated GPU scheduling", true, "reboot required");

            if (g != null && g.Vendor == "nvidia")
            {
                Add(p, "NVIDIA clocks", g.HasNvidiaSmi
                    ? "Persistence mode on, PowerMizer disabled, clock lock to max boost"
                    : "PowerMizer disabled via registry (nvidia-smi not on PATH)",
                    true, g.HasNvidiaSmi ? "" : "install driver tools for the clock lock");
            }
            else if (g != null && g.Vendor == "amd")
            {
                Add(p, "AMD clocks", "Power plan and driver-side performance mode", true,
                    "AMD clock offsets need Adrenalin - not scriptable safely");
            }

            Add(p, "Input", "Mouse acceleration off, USB selective suspend off", true, "");
            Add(p, "Network", "Nagle off, Wi-Fi power save off, NIC power management off", true, "");
            Add(p, "Capture", "Game DVR and Game Bar disabled", true, "");

            // --- firmware-only list
            p.BiosOnly.Add("CPU core ratio / PBO / undervolt - firmware only.");
            p.BiosOnly.Add("GPU core and memory clock offsets - vendor tool or firmware only.");
            if (h.CpuVendor.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0)
                p.BiosOnly.Add("Intel: enable Resizable BAR and check the power limits (PL1/PL2) in BIOS.");
            if (h.CpuVendor.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0)
                p.BiosOnly.Add("AMD: enable PBO and set the curve optimiser in BIOS for real clock gains.");
            p.BiosOnly.Add("Fan curves - firmware or vendor utility only.");

            return p;
        }

        private static void Add(TunePlan p, string lever, string detail, bool applied, string note)
        {
            TuneDecision d = new TuneDecision();
            d.Lever = lever;
            d.Detail = detail;
            d.Applied = applied;
            d.Note = note;
            p.Decisions.Add(d);
        }

        /// <summary>Applies the plan. Returns the ids that were pushed through the engine.</summary>
        public static List<string> Execute(TunePlan plan, List<Tweak> catalog, Action<string> progress)
        {
            List<string> ids = new List<string>();
            ids.Add("power-plan");
            ids.Add("core-parking");
            ids.Add("cpu-boost");
            if (plan.Profile.IndexOf("Laptop", StringComparison.OrdinalIgnoreCase) < 0)
                ids.Add("cpu-min-state");
            ids.Add("mm-games-task");
            ids.Add("mm-responsiveness");
            ids.Add("hags");
            ids.Add("gpu-priority");
            // On a laptop this keeps the NVIDIA chip from ever idling down, which
            // also blocks Optimus from switching it off: hot and a flat battery.
            if (plan.Profile.IndexOf("Laptop", StringComparison.OrdinalIgnoreCase) < 0)
                ids.Add("nvidia-maxperf");
            ids.Add("mouse-accel");
            ids.Add("mouse-sens");
            ids.Add("kbd-repeat");
            ids.Add("usb-suspend");
            ids.Add("nagle-off");
            ids.Add("tcp-global");
            ids.Add("tcp-params");
            ids.Add("wifi-powersave");
            ids.Add("nic-powersave");
            ids.Add("game-dvr");
            ids.Add("game-dvr-policy");
            ids.Add("gamebar-off");
            ids.Add("fullscreen-exclusive");
            ids.Add("game-mode");

            List<string> done = new List<string>();
            ApplyReport report = new ApplyReport();

            for (int i = 0; i < ids.Count; i++)
            {
                Tweak t = Find(catalog, ids[i]);
                if (t == null) continue;
                if (progress != null) progress(t.Name);
                if (t.IsApplied()) { report.Skipped++; done.Add(t.Id); continue; }
                if (Engine.Apply(t, report)) done.Add(t.Id);
            }

            Logger.Section("ai overclock");
            Logger.Line("profile: " + plan.Profile + "  score: " + plan.Score);
            Logger.Line(report.Summary);

            return done;
        }

        public static Tweak Find(List<Tweak> catalog, string id)
        {
            for (int i = 0; i < catalog.Count; i++)
                if (string.Equals(catalog[i].Id, id, StringComparison.OrdinalIgnoreCase)) return catalog[i];
            return null;
        }

        /// <summary>
        /// Locks the NVIDIA core clock to its maximum boost value. This is the only
        /// real clock lever available without NVAPI: it stops the driver downclocking,
        /// which holds the top bin under sustained load. Revert with -rgc.
        /// </summary>
        public static string LockNvidiaClocks()
        {
            ShellResult q = Shell.Run("nvidia-smi.exe",
                "--query-gpu=clocks.max.sm,temperature.gpu,power.draw,power.limit --format=csv,noheader,nounits", 15000);
            if (!q.Ok || q.Trimmed.Length == 0)
                return "nvidia-smi not available - clock lock skipped";

            string[] parts = q.Trimmed.Split(',');
            if (parts.Length < 4) return "nvidia-smi returned an unexpected format";

            int maxSm, temp;
            if (!int.TryParse(parts[0].Trim(), out maxSm)) return "could not parse max SM clock";
            int.TryParse(parts[1].Trim(), out temp);

            if (temp >= 83)
                return "GPU already at " + temp + " C - clock lock skipped, cooling first";

            ShellResult r = Shell.Run("nvidia-smi.exe", "-lgc " + maxSm, 20000);
            if (!r.Ok) return "clock lock rejected: " + r.Trimmed;

            Logger.Ok("nvidia clock lock " + maxSm + " MHz");
            return "core clock locked to " + maxSm + " MHz (" + parts[2].Trim() + " / " + parts[3].Trim() + " W, " + temp + " C)";
        }

        public static string UnlockNvidiaClocks()
        {
            ShellResult r = Shell.Run("nvidia-smi.exe", "-rgc", 20000);
            if (r.Ok) Logger.Ok("nvidia clock lock released");
            return r.Ok ? "clock lock released" : "no clock lock to release";
        }

        public static string GpuThermals()
        {
            ShellResult q = Shell.Run("nvidia-smi.exe",
                "--query-gpu=temperature.gpu,power.draw,power.limit,clocks.sm,utilization.gpu --format=csv,noheader", 15000);
            return q.Ok ? q.Trimmed : "";
        }
    }
}
