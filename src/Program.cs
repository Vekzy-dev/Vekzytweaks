using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

namespace VekzyTweaks
{
    internal static class Program
    {
        public const string Version = "4.0.0";

        private static bool _auto;      // --yes: take every default, ask nothing

        private static int Main(string[] args)
        {
            // The background RAM task: no window, no questions, check and exit.
            if (Has(args, "--purge-standby"))
            {
                try { StandbyAuto.RunOnce(); } catch (Exception ex) { Logger.Warn("ram task: " + ex.Message); }
                return 0;
            }

            _auto = Has(args, "--yes") || Has(args, "-y");
            Ui.Setup();

            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Crash(e.ExceptionObject as Exception);
            };

            if (!IsAdmin())
            {
                Ui.Banner();
                Ui.Bad("VekzyTweaks needs administrator rights.");
                Ui.Dim("Right-click VekzyTweaks.exe and choose \"Run as administrator\".");
                Ui.Pause();
                return 1;
            }

            // One copy at a time, otherwise two copies fight over state.db and
            // the saved values that undo depends on.
            Mutex single = new Mutex(false, @"Global\VekzyTweaks.SingleInstance");
            bool mine;
            try { mine = single.WaitOne(0, false); }
            catch (AbandonedMutexException) { mine = true; }
            if (!mine)
            {
                Ui.Banner();
                Ui.Bad("VekzyTweaks is already running in another window.");
                Ui.Pause();
                return 1;
            }

            Migration.FromDemonTweaks();
            State.Load();
            Logger.Section("VekzyTweaks " + Version + " started");

            Ui.Banner();
            ShowSystem();

            int code;
            if (Has(args, "--list")) code = List();
            else if (Has(args, "--undo")) code = Undo();
            else if (Has(args, "--clean-ram")) code = CleanRamOnly();
            else if (Has(args, "--all")) code = Run(Plan.All());
            else if (_auto) code = Run(Plan.Defaults());
            else
            {
                int pick = Ui.Choice("What do you want to do?", new string[]
                {
                    "Run everything   - no questions, only asks before restarting",
                    "Optimize         - pick what runs",
                    "Clean RAM only",
                    "Undo everything VekzyTweaks changed",
                    "Quit"
                }, 1, false);

                if (pick == 0) code = Run(Plan.All());
                else if (pick == 1) code = Run(Plan.Ask());
                else if (pick == 2) code = CleanRamOnly();
                else if (pick == 3) code = Undo();
                else code = 0;
            }

            State.Save();
            if (!_auto && !Console.IsOutputRedirected) Ui.Pause();
            GC.KeepAlive(single);
            return code;
        }

        // ================================================================ optimize

        /// <summary>What a run does. Filled from the questions, the defaults or "everything".</summary>
        private sealed class Plan
        {
            public int Preset = 1;
            public bool Restore = true, Temp = true, Startup, Ram = true, AutoRam, Lean, Confirm = true, Everything;

            public static Plan Defaults() { return new Plan(); }

            public static Plan All()
            {
                Plan p = new Plan();
                p.Preset = 3;
                p.Startup = p.AutoRam = p.Lean = true;
                p.Confirm = false;
                p.Everything = true;
                return p;
            }

            public static Plan Ask()
            {
                Plan p = new Plan();
                p.Preset = Ui.Choice("Which tweak set?", new string[]
                {
                    "Safe only     - nothing stops working, no downsides at all",
                    "Recommended   - the best mix, Xbox / Store / printers keep working",
                    "Gamer max     - recommended + every non-aggressive gaming, network and power tweak",
                    "Everything    - all tweaks, except ones that turn off security"
                }, 1, false);
                p.Restore = Ui.YesNo("Make a restore point first?", true, false);
                p.Lean = Ui.YesNo("Cut background processes harder? (Lean mode: more services, prefetch, OneDrive, Edge preload)", false, false);
                p.Temp = Ui.YesNo("Clean temp files, caches and old logs?", true, false);
                p.Startup = Ui.YesNo("Turn off third-party startup apps? (drivers and antivirus are kept)", false, false);
                p.Ram = Ui.YesNo("Clean RAM when it's done?", true, false);
                p.AutoRam = Ui.YesNo("Clean RAM automatically in the background every 5 minutes?", false, false);
                return p;
            }
        }

        private static int Run(Plan plan)
        {
            if (plan.Everything)
            {
                Ui.Section("Everything");
                Ui.Line("Every tweak except the ones that turn off security, Lean mode, startup apps off,");
                Ui.Line("temp clean-up, RAM clean and background RAM cleaning. A restore point comes first.");
                Ui.Dim("Nothing more will be asked until the restart question at the end.");
            }

            Ui.Blank();
            Ui.Step("Reading your system");
            int procBefore = Processes();
            List<Tweak> catalog = Catalog.Build();
            List<Tweak> chosen = Presets.Pick(catalog, plan.Preset);
            if (plan.Lean) AddLean(catalog, chosen);
            List<string> dropped = new List<string>();
            chosen = Presets.WithoutConflicts(chosen, catalog, dropped);

            List<Tweak> todo = new List<Tweak>();
            int already = 0;
            foreach (Tweak t in chosen)
            {
                if (t.IsApplied()) already++;
                else todo.Add(t);
            }

            Ui.Line((plan.Everything ? "Everything" : Presets.Names[plan.Preset]) + (plan.Lean && !plan.Everything ? " + Lean mode" : "") +
                    ": " + todo.Count + " to change, " + already + " already set.");
            if (plan.Confirm)
            {
                int aggressive = 0;
                foreach (Tweak t in todo) if (t.Risk == Risk.Aggressive) aggressive++;
                if (aggressive > 0)
                    Ui.Warn(aggressive + " of them are aggressive (real trade-offs). Run with --list to see what each one costs.");
                if (!Ui.YesNo("Start now?", true, _auto)) return 0;
            }

            Stopwatch clock = Stopwatch.StartNew();

            // -------------------------------------------------------- restore point
            if (plan.Restore)
            {
                Ui.Section("Restore");
                Ui.Step("Creating restore point (can take a minute)");
                string msg;
                if (RestorePoint.Create(out msg)) Ui.Ok("Restore point created");
                else Ui.Warn("Windows didn't make a restore point. A registry backup was saved to " + Logger.Dir);
            }

            // --------------------------------------------------------------- tweaks
            Ui.Section("Tweaks");
            ApplyReport report = new ApplyReport();
            for (int i = 0; i < todo.Count; i++)
            {
                Tweak t = todo[i];
                string count = "[" + (i + 1).ToString().PadLeft(todo.Count.ToString().Length) + "/" + todo.Count + "] ";
                int failedBefore = report.Failed;
                Engine.Apply(t, report);
                if (report.Failed > failedBefore) Ui.Fail(count + t.Name);
                else Ui.Ok(count + t.Name);
            }
            if (todo.Count == 0) Ui.Dim("Everything in this set is already on.");
            report.Skipped += already;
            if (dropped.Count > 0)
                Ui.Dim("Skipped " + dropped.Count + " that clash with something already on: " + string.Join(", ", dropped.ToArray()));

            // -------------------------------------------------------------- startup
            if (plan.Startup)
            {
                Ui.Section("Startup");
                List<StartupEntry> entries = Startup.Scan();
                int n = Startup.DisableAllThirdParty(entries, delegate(string name) { Ui.Ok("Off at startup: " + name); });
                if (n == 0) Ui.Dim("Nothing to turn off.");
            }

            // --------------------------------------------------------- auto RAM task
            if (plan.AutoRam)
            {
                Ui.Section("Auto RAM");
                Tweak task = Find(catalog, "ram-standby-autoclear");
                if (task == null) Ui.Fail("Not available on this PC.");
                else if (task.IsApplied()) Ui.Dim("Already set up.");
                else if (Engine.Apply(task, report)) Ui.Ok("Runs every 5 minutes when free memory gets low");
                else Ui.Fail("Couldn't create the scheduled task. Details are in the log.");
            }

            // ----------------------------------------------------------- clean temp
            long freedDisk = 0;
            if (plan.Temp)
            {
                Ui.Section("Clean-up");
                Storage.ReclaimResult r = Storage.ReclaimSafe(null);
                foreach (string s in r.Steps) Ui.Ok(s);
                freedDisk = r.FreedBytes;
            }

            // ------------------------------------------------------------ clean RAM
            long freedRam = 0;
            if (plan.Ram)
            {
                Ui.Section("RAM");
                freedRam = RunCleaner();
            }

            int procAfter = Processes();

            // --------------------------------------------------------------- summary
            clock.Stop();
            Ui.Section("Done");
            Ui.Line("Changed       " + report.Applied);
            Ui.Line("Already set   " + report.Skipped);
            if (report.Failed > 0) Ui.Line("Failed        " + report.Failed);
            if (procBefore > 0 && procAfter > 0)
                Ui.Line("Processes     " + procBefore + " -> " + procAfter + (procAfter < procBefore ? "  (-" + (procBefore - procAfter) + ")" : ""));
            if (plan.Temp) Ui.Line("Disk freed    " + Mb(freedDisk));
            if (plan.Ram) Ui.Line("RAM freed     " + Mb(freedRam));
            Ui.Line("Time          " + clock.Elapsed.ToString(@"m\:ss"));
            foreach (string f in report.Failures) Ui.Dim("  failed: " + f);
            Ui.Dim("Log: " + Logger.Dir);
            if (report.Applied > 0) Ui.Dim("Services that were turned off are fully gone after the restart, so the process count drops more then.");
            Ui.Blank();

            if (report.Applied > 0)
            {
                Ui.Warn("Restart your PC so every change takes effect.");
                if (Ui.YesNo("Restart now?", false, _auto))
                {
                    State.Save();
                    Shell.Run("shutdown.exe", "/r /t 5 /c \"VekzyTweaks: restarting to finish\"", 10000);
                    Ui.Line("Restarting in 5 seconds...");
                }
            }
            return report.Failed > 0 ? 2 : 0;
        }

        /// <summary>Lean mode's process cuts, added to the run's list (conflicts get filtered after).</summary>
        private static void AddLean(List<Tweak> catalog, List<Tweak> chosen)
        {
            HashSet<string> have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Tweak t in chosen) have.Add(t.Id);
            List<string> ids = new List<string>(LeanMode.Always);
            ids.AddRange(LeanMode.Deep);
            foreach (string id in ids)
            {
                Tweak t = Find(catalog, id);
                if (t != null && !t.LowersSecurity && have.Add(t.Id)) chosen.Add(t);
            }
            // every non-aggressive service cut, the way Lean mode does it
            foreach (Tweak t in catalog)
                if (t.Category == Catalog.CatServices && t.Risk != Risk.Aggressive && !t.LowersSecurity && have.Add(t.Id))
                    chosen.Add(t);
        }

        private static int Processes()
        {
            try { return System.Diagnostics.Process.GetProcesses().Length; }
            catch { return 0; }
        }

        // ================================================================ RAM only

        private static int CleanRamOnly()
        {
            Ui.Section("RAM");
            long freed = RunCleaner();
            Ui.Blank();
            Ui.Line("RAM freed: " + Mb(freed));
            return 0;
        }

        private static long RunCleaner()
        {
            Memory.Snapshot m = Memory.Read();
            Ui.Dim("Before: " + Gb(m.TotalPhysBytes - m.AvailPhysBytes) + " of " + Gb(m.TotalPhysBytes) + " in use (" + m.LoadPercent + "%)");
            Cleaner.Result r = Cleaner.Run(delegate(Cleaner.Area a)
            {
                string note = a.Note.Length > 0 ? "  (" + a.Note + ")" : "";
                if (a.Ok) Ui.Ok(a.Name + note);
                else Ui.Dim("  -  " + a.Name + " skipped" + note);
            });
            m = Memory.Read();
            Ui.Dim("After:  " + Gb(m.TotalPhysBytes - m.AvailPhysBytes) + " of " + Gb(m.TotalPhysBytes) + " in use (" + m.LoadPercent + "%)");
            return Math.Max(0, r.FreedBytes);
        }

        // ==================================================================== list

        private static int List()
        {
            List<Tweak> catalog = Catalog.Build();
            List<HashSet<string>> sets = new List<HashSet<string>>();
            for (int p = 0; p < Presets.Names.Length; p++)
            {
                HashSet<string> ids = new HashSet<string>();
                foreach (Tweak t in Presets.Pick(catalog, p)) ids.Add(t.Id);
                sets.Add(ids);
            }

            Ui.Dim("Presets: S = Safe only, R = Recommended, G = Gamer max, E = Everything. A dash means no preset runs it.");
            foreach (string cat in Catalog.Categories)
            {
                bool header = false;
                foreach (Tweak t in catalog)
                {
                    if (t.Category != cat) continue;
                    if (!header) { Ui.Section(cat); header = true; }
                    string tags = "";
                    string letters = "SRGE";
                    for (int p = 0; p < sets.Count; p++) tags += sets[p].Contains(t.Id) ? letters[p] : ' ';
                    if (tags.Trim().Length == 0) tags = "  - ";
                    string flags = t.Risk == Risk.Safe ? "" : "  [" + t.Risk.ToString().ToLowerInvariant() + "]";
                    if (t.LowersSecurity) flags += "  [lowers security]";
                    if (t.Irreversible) flags += "  [permanent]";
                    Ui.Line(tags + "  " + t.Name + flags + (t.IsApplied() ? "  (on)" : ""));
                    Ui.Dim("        " + t.What);
                    if (t.Breaks.Length > 0) Ui.Dim("        cost: " + t.Breaks);
                }
            }
            Ui.Blank();
            Ui.Line(catalog.Count + " tweaks on this PC.");
            return 0;
        }

        // ==================================================================== undo

        private static int Undo()
        {
            Ui.Section("Undo");
            Ui.Line("This puts back every setting VekzyTweaks changed, using the values saved before each change.");
            Ui.Dim("Settings that were already like that before VekzyTweaks are left alone.");
            if (!Ui.YesNo("Undo everything?", false, _auto)) return 0;

            Ui.Step("Reading your system");
            List<Tweak> catalog = Catalog.Build();
            ApplyReport r = new ApplyReport();
            for (int i = catalog.Count - 1; i >= 0; i--)
            {
                Tweak t = catalog[i];
                if (t.OneShot || !Engine.AppliedByUs(t)) continue;
                int failedBefore = r.Failed;
                Engine.Revert(t, r);
                if (r.Failed > failedBefore) Ui.Fail(t.Name);
                else Ui.Ok("Put back: " + t.Name);
            }

            List<StartupEntry> parked = new List<StartupEntry>();
            foreach (StartupEntry e in Startup.Scan()) if (!e.Enabled) parked.Add(e);
            if (parked.Count > 0 && Ui.YesNo("Turn " + parked.Count + " startup apps back on?", true, _auto))
            {
                int n = Startup.EnableAll(parked);
                Ui.Ok(n + " startup apps back on");
            }

            Ui.Blank();
            Ui.Line("Put back " + r.Applied + (r.Failed > 0 ? ", failed " + r.Failed : "") + ".");
            if (r.Applied == 0) Ui.Dim("Nothing to undo.");
            else Ui.Warn("Restart your PC to finish.");
            return r.Failed > 0 ? 2 : 0;
        }

        // ================================================================= helpers

        private static void ShowSystem()
        {
            try
            {
                HardwareProfile h = Hardware.Scan();
                Memory.Snapshot m = Memory.Read();
                if (h.CpuName.Length > 0) Ui.Dim("CPU   " + h.CpuName.Trim());
                foreach (GpuInfo g in h.Gpus) Ui.Dim("GPU   " + g.Name.Trim());
                Ui.Dim("RAM   " + Gb(m.TotalPhysBytes) + " (" + m.LoadPercent + "% in use)");
                if (h.OsCaption.Length > 0) Ui.Dim("OS    " + h.OsCaption.Trim() + " " + h.OsBuild);
                Ui.Blank();
            }
            catch (Exception ex) { Logger.Warn("hardware scan: " + ex.Message); }
        }

        private static Tweak Find(List<Tweak> all, string id)
        {
            foreach (Tweak t in all)
                if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        private static string Mb(long bytes)
        {
            return Math.Round(bytes / 1024.0 / 1024.0, 0).ToString("0") + " MB";
        }

        private static string Gb(ulong bytes)
        {
            return (bytes / 1024.0 / 1024.0 / 1024.0).ToString("0.0") + " GB";
        }

        private static bool Has(string[] args, string flag)
        {
            foreach (string a in args)
                if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool IsAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        private static void Crash(Exception ex)
        {
            Logger.Fail("crash: " + (ex == null ? "unknown error" : ex.ToString()));
            try { State.Save(); } catch { }
            Ui.Blank();
            Ui.Bad("Something went wrong: " + (ex == null ? "unknown error" : ex.Message));
            Ui.Dim("Full details are in the log: " + Logger.Dir);
            if (!_auto) Ui.Pause();
            Environment.Exit(1);
        }
    }

    /// <summary>
    /// VekzyTweaks grew out of DemonTweaks. If you used that first, its saved
    /// original values need to come along, otherwise undo here would have
    /// nothing to restore. Runs once, copies, never deletes.
    /// </summary>
    internal static class Migration
    {
        public static void FromDemonTweaks()
        {
            try
            {
                string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                string oldDir = Path.Combine(programData, "DemonTweaks");
                string newState = Path.Combine(Logger.Dir, "state.db");
                if (!Directory.Exists(oldDir) || File.Exists(newState)) return;

                string oldState = Path.Combine(oldDir, "state.db");
                if (File.Exists(oldState)) File.Copy(oldState, newState);

                string oldParked = Path.Combine(oldDir, "startup-disabled");
                if (Directory.Exists(oldParked))
                {
                    string newParked = Path.Combine(Logger.Dir, "startup-disabled");
                    Directory.CreateDirectory(newParked);
                    foreach (string f in Directory.GetFiles(oldParked))
                    {
                        string dest = Path.Combine(newParked, Path.GetFileName(f));
                        if (!File.Exists(dest)) File.Copy(f, dest);
                    }
                }

                using (RegistryKey from = Registry.CurrentUser.OpenSubKey(@"Software\DemonTweaks\DisabledStartup"))
                {
                    if (from != null)
                        using (RegistryKey to = Registry.CurrentUser.CreateSubKey(@"Software\VekzyTweaks\DisabledStartup"))
                            foreach (string name in from.GetValueNames())
                                if (to.GetValue(name) == null)
                                    to.SetValue(name, from.GetValue(name), from.GetValueKind(name));
                }

                Logger.Ok("carried over DemonTweaks state from " + oldDir);
            }
            catch (Exception ex)
            {
                Logger.Warn("DemonTweaks migration: " + ex.Message);
            }
        }
    }
}
