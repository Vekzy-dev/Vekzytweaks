using System;
using System.Collections.Generic;

namespace VekzyTweaks
{
    public sealed class LeanResult
    {
        public double UsedBeforeGb;
        public double UsedAfterGb;
        public int ProcBefore;
        public int ProcAfter;
        public int GroupsBefore;
        public int GroupsAfter;
        public int StartupDisabled;
        public int ServicesCut;
        public int TweaksApplied;
        public int TweaksFailed;
        public int Trimmed;
        public double BootSeconds;
        public bool RebootNeeded;
        public List<string> Steps = new List<string>();

        public double UsedDeltaGb { get { return Math.Round(UsedAfterGb - UsedBeforeGb, 2); } }
        public int ProcDelta { get { return ProcAfter - ProcBefore; } }

        public void Step(string text)
        {
            Steps.Add(text);
            Logger.Line("lean: " + text);
        }
    }

    /// <summary>
    /// The focused boot / memory / process pass. Everything it applies is a
    /// catalog tweak, so Revert Everything undoes it along with the rest.
    /// </summary>
    public static class LeanMode
    {
        /// <summary>Always applied. None of these touch a device, a driver or an audio stack.</summary>
        internal static readonly string[] Always = new string[]
        {
            "memory-8gb",           // every RAM-derived knob to 8 GB values
            "large-cache-off",      // file cache stops growing to fill RAM
            "background-apps",      // store apps stop running off-focus
            "search-web",           // search stops fetching the web
            "consumer-features",    // no suggested-app installs
            "suggestions",          // no start menu suggestion churn
            "activity-history",     // no timeline database
            "tailored",             // no tailored experience fetches
            "copilot-off",
            "game-dvr",             // no always-on capture buffer
            "game-dvr-policy",
            "delivery-opt",         // no peer update seeding
            "telemetry-policy",     // minimum telemetry
            "startup-delay",        // startup apps launch without the 10 s wait
            "boot-timeout",         // boot menu waits 3 s not 30
            "x-widgets",            // widgets process gone
            "x-teams-chat",         // chat process gone
            "x-recall",             // recall snapshotting off
            "x-search-highlights",
            "x-spotlight",          // spotlight background task off
            "x-autoplay",
            "x-remote-assist"
        };

        /// <summary>Added by the deep pass. Still reversible, still nothing device-level.</summary>
        internal static readonly string[] Deep = new string[]
        {
            "no-boot-gui",          // boot logo animation skipped
            "x-edge-preload",       // edge stops preloading at logon
            "x-onedrive",           // onedrive autostart off
            "prefetch-off",         // prefetcher off (memory-8gb already sets the values)
            "sysmain-off"           // sysmain service stopped
        };

        public static LeanResult Run(List<Tweak> catalog, bool deep, Action<string> progress)
        {
            LeanResult r = new LeanResult();

            if (progress != null) progress("measuring before");
            Memory.Snapshot before = Memory.Read();
            r.UsedBeforeGb = before.UsedGb;

            CensusSnapshot cb = Census.Take();
            r.ProcBefore = cb.ProcessCount;
            r.GroupsBefore = cb.Groups.Count;

            BootReport boot = BootTime.Read();
            r.BootSeconds = boot.LastSeconds;

            r.Step("baseline: " + r.UsedBeforeGb + " GB in use, " + r.ProcBefore + " processes");

            // ---- startup ------------------------------------------------------
            if (progress != null) progress("startup entries");
            List<StartupEntry> entries = Startup.Scan();
            r.StartupDisabled = Startup.DisableAllThirdParty(entries, null);
            r.Step("startup entries parked: " + r.StartupDisabled + " of " +
                   entries.Count + " (microsoft entries left alone)");

            // ---- catalog tweaks ----------------------------------------------
            ApplyReport report = new ApplyReport();
            int applied = ApplySet(catalog, Always, report, progress);
            if (deep) applied += ApplySet(catalog, Deep, report, progress);

            // ---- services -----------------------------------------------------
            if (progress != null) progress("services");
            for (int i = 0; i < catalog.Count; i++)
            {
                Tweak t = catalog[i];
                if (t.Category != Catalog.CatServices) continue;
                if (t.Risk == Risk.Aggressive) continue;
                if (!deep && t.Risk != Risk.Safe) continue;
                if (t.IsApplied()) continue;
                if (Engine.Apply(t, report))
                {
                    applied++;
                    r.ServicesCut++;
                }
            }
            r.Step("services cut: " + r.ServicesCut + (deep ? " (deep: moderate included)" : " (safe only)"));

            r.TweaksApplied = applied;
            r.TweaksFailed = report.Failed;
            r.RebootNeeded = report.RebootNeeded;

            // ---- reclaim now --------------------------------------------------
            if (progress != null) progress("purging standby list");
            Memory.FlushModifiedList();
            Memory.EmptyWorkingSets();
            Memory.PurgeStandbyList();
            r.Trimmed = Memory.TrimProcesses(null);
            r.Step("working sets trimmed: " + r.Trimmed);

            // ---- measure ------------------------------------------------------
            if (progress != null) progress("measuring after");
            Memory.Snapshot after = Memory.Read();
            r.UsedAfterGb = after.UsedGb;

            CensusSnapshot ca = Census.Take();
            r.ProcAfter = ca.ProcessCount;
            r.GroupsAfter = ca.Groups.Count;

            r.Step("result: " + r.UsedAfterGb + " GB in use, " + r.ProcAfter + " processes");

            Logger.Section("lean mode");
            Logger.Line("applied " + r.TweaksApplied + ", failed " + r.TweaksFailed +
                        ", ram " + r.UsedBeforeGb + " -> " + r.UsedAfterGb + " GB, procs " +
                        r.ProcBefore + " -> " + r.ProcAfter);

            return r;
        }

        private static int ApplySet(List<Tweak> catalog, string[] ids, ApplyReport report, Action<string> progress)
        {
            int n = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                Tweak t = AiTune.Find(catalog, ids[i]);
                if (t == null) { Logger.Warn("lean: no tweak " + ids[i]); continue; }
                if (t.IsApplied()) continue;
                if (progress != null) progress(t.Name);
                if (Engine.Apply(t, report)) n++;
            }
            return n;
        }

        /// <summary>Purge + trim without applying anything. Returns processes trimmed.</summary>
        public static int TrimNow()
        {
            Memory.FlushModifiedList();
            Memory.EmptyWorkingSets();
            Memory.PurgeStandbyList();
            return Memory.TrimProcesses(null);
        }

        /// <summary>
        /// What this machine can actually reach. Stated plainly because a tool
        /// that promises 2 GB with Defender and every UWP service running is lying.
        /// </summary>
        public static string Floor()
        {
            return "windows 11 with defender on idles around 2.5-3.0 GB and 110-150 processes. " +
                   "2.0 GB and 70 processes needs defender off, no store apps, no onedrive, " +
                   "and most services disabled - the extreme tier does that, and it is a " +
                   "different machine to use afterwards.";
        }
    }
}
