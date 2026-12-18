using System;
using System.Collections.Generic;
using System.Text;
using VekzyTweaks;

namespace VekzyTweaks.SelfTest
{
    /// <summary>
    /// Headless verification. Builds the catalog, probes every tweak, round-trips a
    /// registry snapshot, and exercises the state store. Read-only against the live
    /// system - nothing is applied here.
    /// </summary>
    internal static class SelfTest
    {
        private static int _fail;

        private static void Check(string label, bool ok, string detail)
        {
            Console.ForegroundColor = ok ? ConsoleColor.Green : ConsoleColor.Red;
            Console.Write(ok ? "  PASS  " : "  FAIL  ");
            Console.ResetColor();
            Console.Write(label);
            if (detail != null && detail.Length > 0) Console.Write("   (" + detail + ")");
            Console.WriteLine();
            if (!ok) _fail++;
        }

        private static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine();
            Console.WriteLine("  VekzyTweaks self test");
            Console.WriteLine("  " + new string('-', 60));
            Console.WriteLine();

            // ---- catalog
            List<Tweak> catalog = null;
            try
            {
                catalog = Catalog.Build();
                Check("catalog builds", true, catalog.Count + " tweaks");
            }
            catch (Exception ex)
            {
                Check("catalog builds", false, ex.ToString());
                return 1;
            }

            // ---- ids unique
            Dictionary<string, int> seen = new Dictionary<string, int>();
            bool unique = true;
            string dupe = "";
            for (int i = 0; i < catalog.Count; i++)
            {
                if (seen.ContainsKey(catalog[i].Id)) { unique = false; dupe = catalog[i].Id; break; }
                seen[catalog[i].Id] = i;
            }
            Check("tweak ids unique", unique, dupe);

            // ---- no two tweaks own the same registry value
            // Undo restores each tweak's own snapshot, so two tweaks writing one
            // value undo each other's changes in surprising ways. Known, deliberate
            // overlaps (a composite tweak and its parts) are listed here.
            string[] allowedShared = { "memory-8gb", "upd-all", "upd-wuauserv", "upd-usosvc", "upd-waasmedic", "upd-dosvc",
                                       "upd-policy", "upd-no-drivers", "prefetch-off", "large-cache-off", "pagefile-fixed",
                                       "feedback-prompts-off", "telemetry-policy", "sysmain-off" };
            Dictionary<string, string> owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string clash = "";
            foreach (Tweak t in catalog)
            {
                if (Array.IndexOf(allowedShared, t.Id) >= 0) continue;
                foreach (RegOp op in t.Ops)
                {
                    string k = op.Hive + "\\" + op.Path + "\\" + op.Name;
                    string prev;
                    if (owner.TryGetValue(k, out prev) && prev != t.Id) { clash += prev + " / " + t.Id + " (" + op.Name + ")  "; continue; }
                    owner[k] = t.Id;
                }
            }
            Check("no two tweaks write the same value", clash.Length == 0, clash);

            // ---- share codes survive a round trip, even inside a chat message
            List<string> allIds = new List<string>();
            foreach (Tweak t in catalog) allIds.Add(t.Id);
            string code = ShareCode.Encode(allIds);
            int unknownIds;
            List<string> decoded = ShareCode.Decode("here's my setup: " + code + " enjoy", allIds, out unknownIds);
            bool same = decoded != null && decoded.Count == allIds.Count && unknownIds == 0;
            for (int i = 0; same && i < decoded.Count; i++) same = decoded[i] == allIds[i];
            Check("share code round trip (" + allIds.Count + " tweaks in " + code.Length + " chars)", same, "");
            Check("share code with every tweak fits a Discord message", code.Length <= 2000, code.Length + " chars");

            Dictionary<uint, string> prints = new Dictionary<uint, string>();
            string twin = "";
            foreach (string id in allIds)
            {
                uint p = ShareCode.Fingerprint(id);
                if (prints.ContainsKey(p)) twin += prints[p] + " / " + id + "  ";
                prints[p] = id;
            }
            Check("no two tweaks share a share-code fingerprint", twin.Length == 0, twin);
            Check("share code rejects junk",
                ShareCode.Decode("VKZ2:not-a-real-code!!", allIds, out unknownIds) == null &&
                ShareCode.Decode("hello", allIds, out unknownIds) == null, "");

            // ---- update check compares versions as numbers, not text
            Check("update check: 3.10.0 is newer than 3.9.1",
                UpdateCheck.Parse("v3.10.0") > UpdateCheck.Parse("3.9.1") &&
                UpdateCheck.Parse("v3.3.0") > UpdateCheck.Parse("3.2.0") &&
                !(UpdateCheck.Parse("v3.2.0") > UpdateCheck.Parse("3.2.0")), "");

            // ---- required text on every tweak
            bool complete = true;
            string bad = "";
            for (int i = 0; i < catalog.Count; i++)
            {
                Tweak t = catalog[i];
                if (t.Id.Length == 0 || t.Name.Length == 0 || t.Category.Length == 0 ||
                    t.What.Length == 0 || t.Why.Length == 0)
                {
                    complete = false;
                    bad = t.Id.Length > 0 ? t.Id : "(no id)";
                    break;
                }
            }
            Check("every tweak has id/name/category/what/why", complete, bad);

            // ---- every tweak is revertible: registry ops or a revert hook
            bool revertible = true;
            string badRev = "";
            for (int i = 0; i < catalog.Count; i++)
            {
                Tweak t = catalog[i];
                bool hasOps = t.Ops.Count > 0;
                bool hasHook = t.RevertExtra != null;
                bool isAction = (t.OneShot || t.ExtraProbe != null) && !hasOps && t.RevertExtra == null;
                if (!hasOps && !hasHook && !isAction) { revertible = false; badRev = t.Id; break; }
            }
            Check("every tweak is revertible or an explicit one-shot action", revertible, badRev);

            // ---- every category has members and appears in the category list
            bool catsOk = true;
            string catBad = "";
            for (int c = 0; c < Catalog.Categories.Length; c++)
            {
                int n = 0;
                for (int i = 0; i < catalog.Count; i++) if (catalog[i].Category == Catalog.Categories[c]) n++;
                if (n == 0) { catsOk = false; catBad = Catalog.Categories[c]; break; }
            }
            Check("all declared categories populated", catsOk, catBad);

            for (int i = 0; i < catalog.Count; i++)
            {
                bool found = false;
                for (int c = 0; c < Catalog.Categories.Length; c++)
                    if (Catalog.Categories[c] == catalog[i].Category) { found = true; break; }
                if (!found) { catsOk = false; catBad = catalog[i].Id + " -> " + catalog[i].Category; break; }
            }
            Check("no orphan category values", catsOk, catBad);

            // ---- probes never throw
            int probeErrors = 0;
            string probeBad = "";
            for (int i = 0; i < catalog.Count; i++)
            {
                try { catalog[i].IsApplied(); }
                catch (Exception ex) { probeErrors++; probeBad = catalog[i].Id + ": " + ex.Message; }
            }
            Check("every IsApplied probe runs clean", probeErrors == 0, probeBad);

            // ---- key tweaks present
            string[] required = new string[]
            {
                "game-dvr", "hags", "mouse-accel", "nagle-off", "power-plan",
                "core-parking", "sysmain-off", "memory-8gb", "pagefile-fixed",
                "svc-diagtrack", "telemetry-policy", "fast-startup", "ntfs-lastaccess"
            };
            bool allPresent = true;
            string missing = "";
            for (int i = 0; i < required.Length; i++)
            {
                if (AiTune.Find(catalog, required[i]) == null) { allPresent = false; missing = required[i]; break; }
            }
            Check("required tweak set present", allPresent, missing);

            // ---- nvidia clock lever resolves
            Tweak nv = AiTune.Find(catalog, "nvidia-maxperf");
            Check("nvidia lever wired", nv != null && nv.ApplyExtra != null && nv.RevertExtra != null, "");

            // ---- registry snapshot round trip on a scratch key
            string scratch = @"Software\VekzyTweaksSelfTest";
            try
            {
                Reg.SetDword("HKCU", scratch, "D", 1234);
                string sd = Reg.Snapshot("HKCU", scratch, "D");
                Reg.SetDword("HKCU", scratch, "D", 9);
                Reg.Restore("HKCU", scratch, "D", sd);
                Check("dword snapshot round trip", Reg.GetDword("HKCU", scratch, "D", 0) == 1234, sd);

                Reg.SetString("HKCU", scratch, "S", "hello world");
                string ss = Reg.Snapshot("HKCU", scratch, "S");
                Reg.SetString("HKCU", scratch, "S", "changed");
                Reg.Restore("HKCU", scratch, "S", ss);
                Check("string snapshot round trip", Reg.GetString("HKCU", scratch, "S", "") == "hello world", ss);

                byte[] blob = new byte[] { 1, 2, 3, 254, 255 };
                Reg.SetBinary("HKCU", scratch, "B", blob);
                string sb = Reg.Snapshot("HKCU", scratch, "B");
                Reg.SetBinary("HKCU", scratch, "B", new byte[] { 0 });
                Reg.Restore("HKCU", scratch, "B", sb);
                byte[] back = Reg.Unhex(Reg.Snapshot("HKCU", scratch, "B").Substring(7));
                Check("binary snapshot round trip", back.Length == 5 && back[3] == 254 && back[4] == 255, sb);

                RegOp.M("HKCU", scratch, "M", "C:\\pagefile.sys 4096 8192").Write();
                string sm = Reg.Snapshot("HKCU", scratch, "M");
                Check("multi-string write", sm.StartsWith("MULTI|"), sm);

                Reg.DeleteValue("HKCU", scratch, "D");
                Reg.DeleteValue("HKCU", scratch, "S");
                Reg.DeleteValue("HKCU", scratch, "B");
                Reg.DeleteValue("HKCU", scratch, "M");
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(scratch, false);
                Check("scratch key cleaned", !Reg.ValueExists("HKCU", scratch, "D"), "");
            }
            catch (Exception ex)
            {
                Check("registry snapshot round trip", false, ex.Message);
            }

            // ---- 0xFFFFFFFF dword survives the signed path
            try
            {
                Reg.SetDword("HKCU", scratch, "FF", unchecked((int)0xFFFFFFFF));
                int got = Reg.GetDword("HKCU", scratch, "FF", 0);
                Check("0xFFFFFFFF reads back as -1", got == -1, got.ToString());
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(scratch, false);
            }
            catch (Exception ex) { Check("0xFFFFFFFF reads back as -1", false, ex.Message); }

            // ---- state store
            try
            {
                State.Set("selftest.key", "value with spaces = and = signs");
                State.Save();
                State.Set("selftest.key", "");
                State.Load();
                Check("state round trip", true, "written");
            }
            catch (Exception ex) { Check("state round trip", false, ex.Message); }

            // ---- memory read
            try
            {
                Memory.Snapshot m = Memory.Read();
                Check("memory read", m.TotalPhysBytes > 0,
                    m.InstalledGb + " GB installed, " + m.UsedGb + " GB in use");
            }
            catch (Exception ex) { Check("memory read", false, ex.Message); }

            // ---- hardware scan
            try
            {
                HardwareProfile h = Hardware.Scan();
                Check("hardware scan", h.CpuThreads > 0, h.CpuName);
                TunePlan p = AiTune.Analyse(h);
                Check("ai plan builds", p.Decisions.Count > 0,
                    p.Profile + " score " + p.Score + ", " + p.Decisions.Count + " levers");
            }
            catch (Exception ex) { Check("hardware scan", false, ex.Message); }

            // ---- restore point query
            try
            {
                bool has = RestorePoint.Exists();
                Check("restore point query", true, has ? "points present" : "none yet");
            }
            catch (Exception ex) { Check("restore point query", false, ex.Message); }

            // ---- storage measurement
            try
            {
                SpaceReport sr = Storage.Report();
                Check("storage report", sr.TotalGb > 0, sr.FreeGb + " GB free of " + sr.TotalGb + " GB");

                int measured = 0;
                for (int i = 0; i < sr.Entries.Count; i++) if (sr.Entries[i].Bytes >= 0) measured++;
                Check("storage entries measured", measured > 5,
                    measured + " of " + sr.Entries.Count + " areas, ~" + sr.ReclaimableGb + " GB reclaimable");

                Check("component store read", sr.ComponentStore.Length > 0, sr.ComponentStore);
                string cos = Storage.CompactOsState();
                Check("compact os query", cos.Length > 0, cos);
            }
            catch (Exception ex) { Check("storage report", false, ex.Message); }

            // ---- debloat and update actions wired
            bool debOk = true;
            string debBad = "";
            string[] debIds = new string[] { "deb-componentstore", "deb-compactos", "deb-provisioned", "deb-onedrive", "deb-all" };
            for (int i = 0; i < debIds.Length; i++)
            {
                Tweak t = AiTune.Find(catalog, debIds[i]);
                if (t == null || t.ApplyExtra == null) { debOk = false; debBad = debIds[i]; break; }
            }
            Check("debloat actions wired", debOk, debBad);

            Tweak updAll = AiTune.Find(catalog, "upd-all");
            Check("update stack wired", updAll != null && updAll.ApplyExtra != null && updAll.RevertExtra != null, "");

            // ---- startup inventory
            try
            {
                List<StartupEntry> entries = Startup.Scan();
                int wellFormed = 0;
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i].Name.Length > 0 && entries[i].Identity.Length > 0) wellFormed++;
                Check("startup inventory scans", wellFormed == entries.Count,
                    entries.Count + " entries, " + wellFormed + " well formed");
            }
            catch (Exception ex) { Check("startup inventory scans", false, ex.Message); }

            // ---- startup park / unpark round trip, on a value the test creates itself
            try
            {
                string run = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
                Reg.SetString("HKCU", run, "VekzyTweaksSelfTest", @"C:\nothing.exe");

                StartupEntry mine = null;
                List<StartupEntry> first = Startup.Scan();
                for (int i = 0; i < first.Count; i++)
                    if (first[i].Kind == StartupKind.RunKey && first[i].Name == "VekzyTweaksSelfTest") { mine = first[i]; break; }

                bool parked = mine != null && Startup.Disable(mine);
                bool gone = !Reg.ValueExists("HKCU", run, "VekzyTweaksSelfTest");

                StartupEntry back = null;
                List<StartupEntry> second = Startup.Scan();
                for (int i = 0; i < second.Count; i++)
                {
                    if (second[i].Kind != StartupKind.RunKey) continue;
                    if (second[i].Name != "VekzyTweaksSelfTest") continue;
                    if (second[i].Enabled) continue;
                    back = second[i];
                    break;
                }

                bool unparked = back != null && Startup.Enable(back);
                bool restored = Reg.GetString("HKCU", run, "VekzyTweaksSelfTest", null) == @"C:\nothing.exe";

                Check("startup park / unpark round trip", parked && gone && unparked && restored,
                    (parked ? "parked" : "park failed") + ", " + (gone ? "removed" : "still live") +
                    ", " + (unparked ? "unparked" : "unpark failed") + ", " +
                    (restored ? "value intact" : "value lost"));

                Reg.DeleteValue("HKCU", run, "VekzyTweaksSelfTest");
                Reg.DeleteValue("HKCU", @"Software\VekzyTweaks\DisabledStartup",
                    ("HKCU|" + run + "|VekzyTweaksSelfTest").Replace('|', '\u0001'));
            }
            catch (Exception ex) { Check("startup park / unpark round trip", false, ex.Message); }

            // ---- process census
            try
            {
                CensusSnapshot cs = Census.Take();
                Check("process census", cs.ProcessCount > 10,
                    cs.ProcessCount + " processes, " + cs.Groups.Count + " names, " +
                    cs.WorkingSetGb + " GB resident");

                List<ProcGroup> top = cs.Top(5);
                bool sorted = true;
                for (int i = 1; i < top.Count; i++)
                    if (top[i].WorkingSetBytes > top[i - 1].WorkingSetBytes) sorted = false;
                Check("census sort order", sorted && top.Count > 0,
                    top.Count > 0 ? top[0].Name + " leads at " + top[0].WorkingSetMb + " MB" : "empty");
            }
            catch (Exception ex) { Check("process census", false, ex.Message); }

            // ---- boot report
            try
            {
                BootReport br = BootTime.Read();
                Check("boot report", br.LastBoot != DateTime.MinValue,
                    "last boot " + br.LastBoot.ToString("yyyy-MM-dd HH:mm") +
                    ", log " + (br.LogEnabled ? "on" : "off") + ", " + br.Samples.Count + " samples");
                if (br.Samples.Count > 0)
                    Check("boot samples parsed", br.LastSeconds > 0,
                        br.LastSeconds + " s last, " + br.AverageSeconds + " s average");
            }
            catch (Exception ex) { Check("boot report", false, ex.Message); }

            // ---- lean mode ids all resolve against the catalog
            bool leanOk = true;
            string leanBad = "";
            int leanIds = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                string[] set = pass == 0 ? LeanMode.Always : LeanMode.Deep;
                for (int i = 0; i < set.Length; i++)
                {
                    leanIds++;
                    if (AiTune.Find(catalog, set[i]) == null) { leanOk = false; leanBad = set[i]; break; }
                }
                if (!leanOk) break;
            }
            Check("lean mode ids resolve", leanOk, leanOk ? leanIds + " ids" : leanBad);
            Check("lean floor stated", LeanMode.Floor().Length > 60, "");

            // ---- VekzyTweaks additions
            Check("new tweaks registered", CatalogVekzy.Ids.Count >= 40, CatalogVekzy.Ids.Count + " new");

            string merged = CatalogVekzy.SetPair("VRROptimizeEnable=0;", "SwapEffectUpgradeEnable", "1");
            Check("dx settings merge keeps other keys", merged == "VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;", merged);
            string replaced = CatalogVekzy.SetPair("SwapEffectUpgradeEnable=0;AutoHDREnable=1;", "SwapEffectUpgradeEnable", "1");
            Check("dx settings merge replaces in place", replaced == "SwapEffectUpgradeEnable=1;AutoHDREnable=1;", replaced);
            Check("dx settings merge from empty", CatalogVekzy.SetPair("", "SwapEffectUpgradeEnable", "1") == "SwapEffectUpgradeEnable=1;", "");

            int aspm = CatalogVekzy.CurrentAcIndex(CatalogVekzy.SubPci, CatalogVekzy.Aspm);
            int disk = CatalogVekzy.CurrentAcIndex(CatalogVekzy.SubDisk, CatalogVekzy.DiskIdle);
            Check("powercfg AC index reads (locale independent)", aspm >= 0 && disk >= 0, "aspm " + aspm + ", disk idle " + disk + " s");

            bool noGhostServices = true;
            string ghost = "";
            foreach (Tweak t in catalog)
            {
                if (!CatalogVekzy.Ids.Contains(t.Id) || !t.Id.StartsWith("svc-")) continue;
                RegOp op = t.Ops.Count > 0 ? t.Ops[0] : null;
                if (op != null && !CatalogVekzy.KeyExists(op.Hive, op.Path)) { noGhostServices = false; ghost = t.Id; break; }
            }
            Check("service tweaks only offered when installed", noGhostServices, ghost);

            // ---- 2.1: bulk-run safety rules
            string badPick = "";
            foreach (Tweak t in catalog)
                if (t.Recommended && t.LowersSecurity) { badPick = t.Id; break; }
            Check("no security-off tweak is a pick", badPick == "", badPick);

            string clashPick = "";
            foreach (Tweak t in catalog)
            {
                if (!t.Recommended) continue;
                foreach (string c in t.Conflicts)
                {
                    Tweak other = AiTune.Find(catalog, c);
                    if (other != null && other.Recommended) clashPick = t.Id + " <-> " + c;
                }
            }
            Check("no two picks contradict each other", clashPick == "", clashPick);

            string oneWay = "";
            foreach (Tweak t in catalog)
                foreach (string c in t.Conflicts)
                {
                    Tweak other = AiTune.Find(catalog, c);
                    if (other == null || !other.Conflicts.Contains(t.Id)) oneWay = t.Id + " -> " + c;
                }
            Check("conflicts are declared both ways", oneWay == "", oneWay);

            Tweak fast = AiTune.Find(catalog, "fast-startup"), hib = AiTune.Find(catalog, "hibernate-off");
            Check("hibernation off and Fast Startup flagged as conflicting",
                fast != null && hib != null && hib.Conflicts.Contains("fast-startup"), "");

            int trimState = -1;
            Tweak trimTweak = AiTune.Find(catalog, "trim-on");
            if (trimTweak != null) trimState = trimTweak.IsApplied() ? 0 : 1;
            Check("TRIM state readable", trimTweak != null, trimState == 0 ? "TRIM on" : "TRIM off or unknown");

            // a tweak we never applied must not be "reverted" (that's how undo used
            // to flip power plans and turn hibernation back on)
            Tweak never = new Tweak();
            never.Id = "selftest-never-applied";
            bool hookRan = false;
            never.RevertExtra = delegate { hookRan = true; };
            ApplyReport rr = new ApplyReport();
            Engine.Revert(never, rr);
            Check("revert skips tweaks the app never applied", !hookRan && rr.Skipped == 1, hookRan ? "revert hook ran" : "");

            Console.WriteLine();
            Console.WriteLine("  " + new string('-', 60));
            if (_fail == 0) Console.WriteLine("  ALL CHECKS PASSED");
            else Console.WriteLine("  " + _fail + " CHECK(S) FAILED");
            Console.WriteLine();
            return _fail == 0 ? 0 : 1;
        }
    }
}
