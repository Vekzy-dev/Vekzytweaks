using System;
using System.Collections.Generic;

namespace VekzyTweaks
{
    public sealed class ApplyReport
    {
        public int Applied;
        public int Skipped;
        public int Failed;
        public List<string> Failures = new List<string>();
        public bool RebootNeeded;

        public string Summary
        {
            get
            {
                string s = "applied " + Applied + ", already on " + Skipped + ", failed " + Failed;
                if (RebootNeeded) s += "  [reboot recommended]";
                return s;
            }
        }
    }

    public static class Engine
    {
        /// <summary>
        /// Snapshots every value a tweak will touch, writes the target values,
        /// then runs the extra work. Snapshot is stored before the write so a
        /// half-applied tweak can still be reverted exactly.
        /// </summary>
        public static bool Apply(Tweak t, ApplyReport report)
        {
            try
            {
                for (int i = 0; i < t.Ops.Count; i++)
                {
                    RegOp op = t.Ops[i];
                    string key = "snap:" + t.Id + ":" + i;
                    if (State.Get(key, "") == "")
                        State.Set(key, Reg.Snapshot(op.Hive, op.Path, op.Name));
                }

                for (int i = 0; i < t.Ops.Count; i++) t.Ops[i].Write();

                if (t.ApplyExtra != null) t.ApplyExtra();

                State.SetBool("tweak:" + t.Id, true);
                State.Save();

                if (t.NeedsReboot && report != null) report.RebootNeeded = true;
                if (report != null) report.Applied++;
                Logger.Ok("apply " + t.Id);
                return true;
            }
            catch (Exception ex)
            {
                if (report != null)
                {
                    report.Failed++;
                    report.Failures.Add(t.Id + ": " + ex.Message);
                }
                Logger.Fail("apply " + t.Id + " - " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Did VekzyTweaks (or DemonTweaks before it) actually make this change?
        /// A tweak can look "on" simply because Windows was already set that way,
        /// and in that case there is nothing of ours to undo.
        /// </summary>
        public static bool AppliedByUs(Tweak t)
        {
            if (State.GetBool("tweak:" + t.Id, false)) return true;
            for (int i = 0; i < t.Ops.Count; i++)
                if (State.Get("snap:" + t.Id + ":" + i, "") != "") return true;
            return false;
        }

        public static bool Revert(Tweak t, ApplyReport report)
        {
            // Running a revert hook for something we never changed is how "undo"
            // ends up switching your power plan to Balanced or turning hibernation
            // back on when you'd turned it off yourself years ago.
            if (!AppliedByUs(t))
            {
                if (report != null) report.Skipped++;
                Logger.Line("revert " + t.Id + " skipped - it was already set like this before the app touched it");
                return true;
            }

            try
            {
                if (t.RevertExtra != null)
                {
                    try { t.RevertExtra(); }
                    catch (Exception ex) { Logger.Warn("revert extra " + t.Id + " - " + ex.Message); }
                }

                for (int i = t.Ops.Count - 1; i >= 0; i--)
                {
                    RegOp op = t.Ops[i];
                    string key = "snap:" + t.Id + ":" + i;
                    string snap = State.Get(key, "");
                    if (snap == "") continue;
                    Reg.Restore(op.Hive, op.Path, op.Name, snap);
                    State.Remove(key);
                }

                State.SetBool("tweak:" + t.Id, false);
                State.Save();

                if (t.NeedsReboot && report != null) report.RebootNeeded = true;
                if (report != null) report.Applied++;
                Logger.Ok("revert " + t.Id);
                return true;
            }
            catch (Exception ex)
            {
                if (report != null)
                {
                    report.Failed++;
                    report.Failures.Add(t.Id + ": " + ex.Message);
                }
                Logger.Fail("revert " + t.Id + " - " + ex.Message);
                return false;
            }
        }

        public static ApplyReport ApplyAll(List<Tweak> tweaks, bool onlyRecommended, Action<string> progress)
        {
            ApplyReport r = new ApplyReport();
            for (int i = 0; i < tweaks.Count; i++)
            {
                Tweak t = tweaks[i];
                if (onlyRecommended && !t.Recommended) continue;
                if (progress != null) progress(t.Name);
                if (t.IsApplied()) { r.Skipped++; continue; }
                Apply(t, r);
            }
            return r;
        }

        public static ApplyReport RevertAll(List<Tweak> tweaks, Action<string> progress)
        {
            ApplyReport r = new ApplyReport();
            for (int i = tweaks.Count - 1; i >= 0; i--)
            {
                Tweak t = tweaks[i];
                if (!AppliedByUs(t)) continue;
                if (progress != null) progress(t.Name);
                Revert(t, r);
            }
            return r;
        }
    }
}
