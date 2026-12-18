using System;
using System.Collections.Generic;

namespace VekzyTweaks
{
    /// <summary>
    /// The four tweak sets you can pick at the start.
    ///
    /// None of them ever run clean-ups that delete files, debloat removals or
    /// tweaks that switch off security (Defender, firewall, UAC, updates).
    /// </summary>
    public static class Presets
    {
        public static readonly string[] Names = { "Safe only", "Recommended", "Gamer max", "Everything" };

        private static readonly string[] GamerCats =
        {
            Catalog.CatGaming, Catalog.CatLatency, Catalog.CatNetwork, Catalog.CatPower
        };

        /// <summary>Things no bulk run should ever touch on its own.</summary>
        public static bool BulkSafe(Tweak t)
        {
            return !t.OneShot && !t.Irreversible && !t.LowersSecurity && t.Category != Catalog.CatDebloat;
        }

        public static List<Tweak> Pick(List<Tweak> all, int preset)
        {
            List<Tweak> l = new List<Tweak>();
            foreach (Tweak t in all)
            {
                if (!BulkSafe(t)) continue;
                bool take;
                switch (preset)
                {
                    case 0: take = t.Risk == Risk.Safe; break;
                    case 1: take = t.Recommended; break;
                    case 2: take = t.Recommended || (Array.IndexOf(GamerCats, t.Category) >= 0 && t.Risk != Risk.Aggressive); break;
                    default: take = true; break;
                }
                if (take) l.Add(t);
            }
            return l;
        }

        /// <summary>
        /// Drops anything that contradicts a tweak earlier in the list or one
        /// that's already on, so a run never turns on both sides of a pair.
        /// </summary>
        public static List<Tweak> WithoutConflicts(List<Tweak> list, List<Tweak> all, List<string> dropped)
        {
            Dictionary<string, Tweak> byId = new Dictionary<string, Tweak>(StringComparer.OrdinalIgnoreCase);
            foreach (Tweak t in all) byId[t.Id] = t;

            HashSet<string> chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<Tweak> clean = new List<Tweak>();
            foreach (Tweak t in list)
            {
                bool clash = false;
                foreach (string c in t.Conflicts)
                {
                    Tweak other;
                    if (chosen.Contains(c) || (byId.TryGetValue(c, out other) && other.IsApplied())) { clash = true; break; }
                }
                if (clash) { if (dropped != null) dropped.Add(t.Name); continue; }
                chosen.Add(t.Id);
                clean.Add(t);
            }
            return clean;
        }
    }
}
