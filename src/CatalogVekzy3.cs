using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Win32;

namespace VekzyTweaks
{
    /// <summary>
    /// Third batch: the Taskbar category, plus a few housekeeping tweaks. The
    /// taskbar tweaks that already existed elsewhere (widgets, chat, Task View,
    /// search box...) move into Taskbar too, so they're all in one place.
    /// Most of these show up after Explorer restarts; the app offers to do that.
    /// </summary>
    internal static partial class CatalogVekzy
    {
        /// <summary>Existing tweaks that really belong in the Taskbar category.</summary>
        private static readonly string[] MoveToTaskbar =
        {
            "x-widgets", "x-teams-chat", "taskbar-anim", "aeropeek", "taskbar-end-task", "taskbar-left",
            "taskview-button-off", "search-icon-only", "meet-now-off", "news-feed-off", "x-search-highlights"
        };

        private static void Batch3(List<Tweak> l)
        {
            Taskbar(l);
            Housekeeping(l);
            Essentials(l);
            EssentialsTaskbar(l);
            Batch4(l);
        }

        internal static void MoveCategories(List<Tweak> all)
        {
            foreach (Tweak t in all)
                if (Array.IndexOf(MoveToTaskbar, t.Id) >= 0) t.Category = Catalog.CatTaskbar;
        }

        // ================================================================ taskbar

        private static void Taskbar(List<Tweak> l)
        {
            l.Add(Catalog.Mk("taskbar-fast-thumbs", Catalog.CatTaskbar, Risk.Safe,
                "Faster taskbar previews",
                "Taskbar window previews appear four times faster when you hover.",
                "Hover a taskbar button and the window preview shows up almost instantly instead of after a pause.",
                "Previews can pop up when you just sweep the mouse along the taskbar.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv, "ExtendedUIHoverTime", 100)));

            l.Add(Catalog.Mk("taskbar-no-recent-docs", Catalog.CatTaskbar, Risk.Safe,
                "No recent files in jump lists",
                "Right-click menus on the taskbar stop listing your recent files.",
                "Right-clicking a taskbar icon no longer builds a list of recently opened files, which is slow when some of them sit on a sleeping drive. Also keeps what you opened private when someone looks at your screen.",
                "Jump lists don't show recent files. Pinned items still work.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv, "Start_TrackDocs", 0)));

            l.Add(Catalog.Mk("taskbar-never-combine", Catalog.CatTaskbar, Risk.Safe,
                "Never combine taskbar buttons",
                "Every window gets its own taskbar button with its name.",
                "Every window gets its own labelled button, so you click straight to the one you want instead of opening a stack first.",
                "Uses more taskbar space with lots of windows open.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "TaskbarGlomLevel", 2)));

            l.Add(Catalog.Mk("taskbar-no-badges", Catalog.CatTaskbar, Risk.Safe,
                "No badges on taskbar icons",
                "Removes the little unread counters from taskbar icons.",
                "Removes the unread counters and dots, so the taskbar stops pulling your eye mid-game.",
                "You won't see unread counts on icons. Notifications still arrive.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "TaskbarBadges", 0)));

            l.Add(Catalog.Mk("taskbar-seconds", Catalog.CatTaskbar, Risk.Safe,
                "Show seconds on the clock",
                "The taskbar clock shows seconds.",
                "Handy for timing things. Pure preference.",
                "The clock redraws every second, which costs a tiny bit of CPU.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "ShowSecondsInSystemClock", 1)));

            l.Add(Catalog.Mk("taskbar-no-desktop-corner", Catalog.CatTaskbar, Risk.Safe,
                "Remove the show-desktop corner",
                "Removes the \"show desktop\" sliver at the far right of the taskbar.",
                "No more minimising everything because the mouse slid into the bottom-right corner during a game.",
                "Win+D still shows the desktop.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "TaskbarSd", 0)));

            l.Add(Catalog.Mk("taskbar-small-icons", Catalog.CatTaskbar, Risk.Safe,
                "Small taskbar icons (Windows 10)",
                "Makes the Windows 10 taskbar smaller with small icons.",
                "A slimmer taskbar, more room for the game.",
                "Nothing. Windows 11 ignores it.",
                false, false,
                RegOp.D("HKCU", PExplorerAdv, "TaskbarSmallIcons", 1)));

            l.Add(Catalog.Mk("taskbar-no-people", Catalog.CatTaskbar, Risk.Safe,
                "Remove the People button (Windows 10)",
                "Removes the People button from the Windows 10 taskbar.",
                "One less taskbar button and the contacts app it keeps loaded.",
                "Nothing. Windows 11 doesn't have it.",
                false, true,
                RegOp.D("HKCU", PExplorerAdv + @"\People", "PeopleBand", 0)));

            l.Add(Catalog.Mk("taskbar-all-tray-icons", Catalog.CatTaskbar, Risk.Safe,
                "Show every tray icon (Windows 10)",
                "Shows every tray icon instead of hiding some behind the arrow.",
                "Tray icons stop hiding behind the little arrow, so Discord, OBS and your VPN are always one click away.",
                "The tray gets wider. Windows 11 sets this per app in Settings.",
                false, false,
                RegOp.D("HKCU", PExplorer, "EnableAutoTray", 0)));

            l.Add(Catalog.Mk("start-no-recent-apps", Catalog.CatTaskbar, Risk.Safe,
                "No \"Recently added\" in Start",
                "Start stops showing a \"Recently added\" list of apps.",
                "Start stops listing every installer and helper you just ran.",
                "Newly installed apps aren't highlighted. Search still finds them.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecentlyAddedApps", 1)));
        }

        // ================================================================ housekeeping

        private static void Housekeeping(List<Tweak> l)
        {
            l.Add(Catalog.Mk("edge-no-desktop-shortcut", Catalog.CatExplorer, Risk.Safe,
                "Stop Edge putting shortcuts on the desktop",
                "Edge updates stop putting a new shortcut on your desktop.",
                "Every Edge update used to drop its icon back on your desktop. This tells the updater not to.",
                "Nothing.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\EdgeUpdate", "CreateDesktopShortcutDefault", 0)));

            l.Add(Catalog.Mk("no-app-archiving", Catalog.CatStorage, Risk.Safe,
                "Don't archive apps you haven't used",
                "Windows stops removing apps you haven't opened in a while.",
                "Windows quietly removes Store apps it thinks you don't use and re-downloads them when you open them. That's a surprise download right when you want to play.",
                "Unused Store apps keep their disk space.",
                false, true,
                RegOp.D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Appx", "AllowAutomaticAppArchiving", 0)));

            l.Add(Catalog.Mk("maintenance-off", Catalog.CatUpdates, Risk.Moderate,
                "Disable automatic maintenance",
                "Turns off Windows' nightly automatic maintenance run.",
                "Stops the nightly maintenance window (defrag, scans, update staging) from kicking in when the PC goes idle, which is often mid-download or while a game is paused.",
                "You'll want to run Disk Cleanup and optimise drives yourself now and then. Windows Update still works.",
                false, false,
                RegOp.D("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance", "MaintenanceDisabled", 1)));
        }

        // ================================================================ essentials

        private static void Essentials(List<Tweak> l)
        {
            Tweak hz = Catalog.Mk("refresh-max", Catalog.CatGaming, Risk.Safe,
                "Run every monitor at its highest refresh rate",
                "Switches each screen to the fastest refresh rate it supports at its current resolution.",
                "Windows often leaves a 144/165/240 Hz monitor at 60 Hz after a driver update or a new cable. That's the single biggest smoothness win there is, and most people never notice it's off.",
                "The screen goes black for a second while it switches. You get 15 seconds to confirm the new rate; if the screen stays black, it switches back on its own.",
                false, true);
            hz.ExtraProbe = delegate
            {
                string declined = State.Get("hz.declined", "");
                foreach (Display.Screen s in Display.Screens())
                    if (s.Current < s.Max && !Declined(declined, s)) return false;
                return true;
            };
            hz.ApplyExtra = delegate
            {
                List<Display.Screen> screens = Display.Screens();
                RememberOnce("hz.prior", Display.Describe(screens));
                string declined = State.Get("hz.declined", "");
                List<string> failed = new List<string>();
                foreach (Display.Screen s in screens)
                {
                    if (s.Current >= s.Max || Declined(declined, s)) continue;
                    if (Display.SetRateConfirmed(s.Device, s.Name, s.Current, s.Max))
                    {
                        Logger.Ok("refresh " + s.Name + " " + s.Current + " -> " + s.Max + " Hz");
                        continue;
                    }
                    // Don't offer this rate again on this screen; it didn't work.
                    declined += s.Device + "=" + s.Max + ";";
                    State.Set("hz.declined", declined);
                    State.Save();
                    failed.Add(s.Name + " (" + s.Max + " Hz)");
                }
                if (failed.Count > 0)
                    throw new InvalidOperationException("kept the old refresh rate on " + string.Join(", ", failed.ToArray()));
            };
            hz.RevertExtra = delegate
            {
                foreach (string part in State.Get("hz.prior", "").Split(';'))
                {
                    int eq = part.LastIndexOf('=');
                    int rate;
                    if (eq > 0 && int.TryParse(part.Substring(eq + 1), out rate)) Display.SetRate(part.Substring(0, eq), rate);
                }
                State.Remove("hz.prior");
                State.Save();
            };
            l.Add(hz);
        }

        private static bool Declined(string declined, Display.Screen s)
        {
            return (";" + declined).IndexOf(";" + s.Device + "=" + s.Max + ";", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void EssentialsTaskbar(List<Tweak> l)
        {
            // Windows 10 keeps the taskbar edge in byte 12 of this blob: 0 left, 1 top, 2 right, 3 bottom.
            const string stuck = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3";
            Tweak right = Catalog.Mk("taskbar-right", Catalog.CatTaskbar, Risk.Safe,
                "Taskbar on the right side (Windows 10)",
                "Moves the taskbar to the right edge of the screen.",
                "On a wide screen, vertical space is the scarce one. A side taskbar gives it back to the game or browser.",
                "Windows 11 can't do this: its taskbar is locked to the bottom, so there it does nothing.",
                false, false);
            right.ExtraProbe = delegate
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(stuck))
                {
                    byte[] b = k == null ? null : k.GetValue("Settings") as byte[];
                    return b != null && b.Length > 12 && b[12] == 2;
                }
            };
            right.ApplyExtra = delegate
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(stuck, true))
                {
                    byte[] b = k == null ? null : k.GetValue("Settings") as byte[];
                    if (b == null || b.Length <= 12) throw new InvalidOperationException("this Windows version doesn't store a taskbar position");
                    RememberOnce("taskbar.edge", b[12].ToString(CultureInfo.InvariantCulture));
                    b[12] = 2;
                    k.SetValue("Settings", b, RegistryValueKind.Binary);
                }
            };
            right.RevertExtra = delegate
            {
                byte edge;
                if (!byte.TryParse(State.Get("taskbar.edge", ""), out edge)) edge = 3;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(stuck, true))
                {
                    byte[] b = k == null ? null : k.GetValue("Settings") as byte[];
                    if (b != null && b.Length > 12) { b[12] = edge; k.SetValue("Settings", b, RegistryValueKind.Binary); }
                }
                State.Remove("taskbar.edge");
                State.Save();
            };
            l.Add(right);
        }
    }
}
