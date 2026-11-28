using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using VekzyTweaks.Gui;

namespace VekzyTweaks
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // The automatic standby clear task: no window, no single-instance lock,
            // check free memory, maybe purge, exit.
            if (Array.IndexOf(args, "--purge-standby") >= 0)
            {
                try { StandbyAuto.RunOnce(); } catch (Exception ex) { Logger.Warn("standby task: " + ex.Message); }
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Last-resort net: log anything that escapes and tell the user where the
            // log is, rather than the default .NET crash box.
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Crash(e.Exception); };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Crash(e.ExceptionObject as Exception);
            };

            // Screenshot runs (--snap) are read-only and never change anything, so
            // they're allowed without admin; everything else needs it.
            if (!IsAdmin() && Array.IndexOf(args, "--snap") < 0)
            {
                MessageBox.Show("VekzyTweaks needs administrator rights to change system settings.\n\n" +
                                "Right-click it and choose \"Run as administrator\".",
                    "VekzyTweaks", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool noIntro = Array.IndexOf(args, "--no-intro") >= 0;
            bool snap = Array.IndexOf(args, "--snap") >= 0;

            // One copy at a time. Two copies each hold their own idea of state.db
            // and the last one to save wins, which can wipe the saved values that
            // undo depends on. Screenshot runs are allowed alongside but never save.
            Mutex single = null;
            if (snap) State.ReadOnly = true;
            else
            {
                bool mine = false;
                single = new Mutex(false, @"Global\VekzyTweaks.SingleInstance");
                try
                {
                    // "Restart app" starts us while the old copy is still closing; give it a moment.
                    mine = single.WaitOne(noIntro ? 10000 : 0, false);
                }
                catch (AbandonedMutexException) { mine = true; }   // the last copy crashed; we own it now
                if (!mine)
                {
                    BringExistingToFront();
                    return;
                }
            }

            Migration.FromDemonTweaks();
            State.Load();
            Logger.Section("VekzyTweaks " + MainForm.Version + " started");

            // Build the catalog while the intro plays, it touches the registry a fair bit.
            List<Tweak> catalog = null;
            Exception buildError = null;
            Thread build = new Thread(delegate()
            {
                try { catalog = Catalog.Build(); }
                catch (Exception ex) { buildError = ex; }
            });
            build.IsBackground = true;
            build.Start();

            if (!noIntro && State.GetBool("ui.intro", true))
            {
                using (IntroForm intro = new IntroForm())
                    Application.Run(intro);
            }

            build.Join();
            if (catalog == null)
            {
                Crash(buildError);
                return;
            }
            MainForm main = new MainForm(catalog);
            int snapAt = Array.IndexOf(args, "--snap");
            if (snapAt >= 0 && snapAt + 1 < args.Length)
            {
                string dir = args[snapAt + 1];
                // render off-screen so a screenshot run never pops up on your desktop
                main.StartPosition = FormStartPosition.Manual;
                main.Location = new System.Drawing.Point(-30000, -30000);
                main.ShowInTaskbar = false;
                main.Shown += delegate { main.SnapAllPages(dir); };
            }
            Application.Run(main);
            GC.KeepAlive(single);     // hold the single-instance lock until we actually exit
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int cmd);

        private static void BringExistingToFront()
        {
            System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess();
            foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName(me.ProcessName))
            {
                if (p.Id == me.Id || p.MainWindowHandle == IntPtr.Zero) continue;
                ShowWindow(p.MainWindowHandle, 9);          // SW_RESTORE
                SetForegroundWindow(p.MainWindowHandle);
                return;
            }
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
            string text = ex == null ? "unknown error" : ex.ToString();
            Logger.Fail("crash: " + text);
            State.Save();
            MessageBox.Show("Something went wrong and VekzyTweaks has to close.\n\n" +
                            (ex == null ? "" : ex.Message) + "\n\nThe full details are in the log:\n" + Logger.Dir,
                "VekzyTweaks", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.Exit(1);
        }
    }

    /// <summary>
    /// VekzyTweaks grew out of DemonTweaks. If you used that first, its saved
    /// original values need to come along, otherwise turning a tweak off here
    /// would have nothing to restore. Runs once, copies, never deletes.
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
