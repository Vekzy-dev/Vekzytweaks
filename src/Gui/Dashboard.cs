using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// The big ring on the dashboard: how many of the recommended tweaks are on,
    /// with one button to do the rest. The ring animates when the number changes.
    /// </summary>
    internal sealed class ScoreCard : Card
    {
        private double _target = -1, _shown;
        private string _verdict = "Checking your PC...", _detail = "";
        private readonly Timer _anim = new Timer();
        public readonly FlatButton Go;

        public ScoreCard()
        {
            Heading = "Tuning score";
            Go = new FlatButton("Optimize now", true);
            Go.Height = Theme.D(40);
            Controls.Add(Go);
            _anim.Interval = 16;
            _anim.Tick += delegate
            {
                double d = _target - _shown;
                if (Math.Abs(d) < 0.002) { _shown = _target; _anim.Stop(); }
                else _shown += d * 0.12;
                Invalidate();
            };
            Resize += delegate { Place(); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _anim.Dispose();
            base.Dispose(disposing);
        }

        private int Ring { get { return Math.Max(Theme.D(90), Math.Min(Height - Theme.D(66), Theme.D(160))); } }

        private void Place()
        {
            int x = Theme.D(16) + Ring + Theme.D(24);
            Go.SetBounds(x, Height - Go.Height - Theme.D(18), Math.Max(Theme.D(120), Width - x - Theme.D(18)), Go.Height);
        }

        public void Set(double fraction, string verdict, string detail, bool allDone)
        {
            _target = fraction;
            _verdict = verdict;
            _detail = detail;
            Go.Enabled = !allDone && fraction >= 0;
            Go.SetText(allDone ? "All picks are on" : "Optimize now");
            Place();
            _anim.Start();
        }

        protected override void PaintBody(Graphics g)
        {
            int d = Ring;
            int thick = Theme.D(12);
            Rectangle ring = new Rectangle(Theme.D(16) + thick / 2, Theme.D(44) + thick / 2, d - thick, d - thick);

            using (Pen track = new Pen(Theme.Line, thick))
                g.DrawEllipse(track, ring);

            if (_shown > 0.001)
            {
                using (LinearGradientBrush lg = new LinearGradientBrush(ring, Theme.AccentSoft, Theme.AccentDeep, 45f))
                using (Pen arc = new Pen(lg, thick))
                {
                    arc.StartCap = arc.EndCap = LineCap.Round;
                    g.DrawArc(arc, ring, -90f, (float)(360 * Math.Min(1, _shown)));
                }
            }

            string pct = _target < 0 ? "..." : Math.Round(_shown * 100) + "%";
            Size ps = TextRenderer.MeasureText(g, pct, Theme.Big, Size.Empty, TextFormatFlags.NoPadding);
            Size ls = TextRenderer.MeasureText(g, "tuned", Theme.Small, Size.Empty, TextFormatFlags.NoPadding);
            int cx = ring.X + ring.Width / 2, cy = ring.Y + ring.Height / 2;
            int top = cy - (ps.Height + ls.Height) / 2;
            TextRenderer.DrawText(g, pct, Theme.Big, new Point(cx - ps.Width / 2, top), Theme.Text, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "tuned", Theme.Small, new Point(cx - ls.Width / 2, top + ps.Height), Theme.TextDim, TextFormatFlags.NoPadding);

            int x = Theme.D(16) + d + Theme.D(24);
            int w = Width - x - Theme.D(18);
            Size vs = TextRenderer.MeasureText(g, _verdict, Theme.Heading, new Size(w, 1000), TextFormatFlags.WordBreak);
            TextRenderer.DrawText(g, _verdict, Theme.Heading, new Rectangle(x, Theme.D(50), w, vs.Height), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            int dy = Theme.D(50) + vs.Height + Theme.D(6);
            TextRenderer.DrawText(g, _detail, Theme.Small, new Rectangle(x, dy, w, Math.Max(0, Go.Top - dy - Theme.D(6))), Theme.TextDim,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Before / now numbers since the first launch.</summary>
    internal sealed class ProgressCard : Card
    {
        private readonly List<string[]> _lines = new List<string[]>();
        private string _note = "Measuring...";

        public ProgressCard()
        {
            Heading = "Since you started";
        }

        public void Set(SystemCounts before, SystemCounts now)
        {
            _lines.Clear();
            if (before == null || now == null) { _note = "Measuring..."; Invalidate(); return; }
            Add("Background services", before.Services, now.Services);
            Add("Startup apps", before.Startup, now.Startup);
            Add("Processes", before.Processes, now.Processes);
            _note = "since " + before.When.ToString("d MMM");
            Invalidate();
        }

        private void Add(string label, int before, int now)
        {
            if (before < 0 || now < 0) return;
            _lines.Add(new string[] { label, before.ToString(), now.ToString(), (now - before).ToString() });
        }

        protected override void PaintBody(Graphics g)
        {
            int x = Theme.D(16), w = Width - Theme.D(32);
            int lineH = TextRenderer.MeasureText(g, "Ag", Theme.Body).Height + Theme.D(2);
            int y = Theme.D(36);

            // the note sits next to the heading so the rows get all the room
            Size hs = TextRenderer.MeasureText(g, Heading.ToUpperInvariant(), Theme.Tiny);
            int nx = HeadingX + hs.Width + Theme.D(8);
            TextRenderer.DrawText(g, _note, Theme.Small, new Rectangle(nx, Theme.D(14), x + w - nx, Theme.D(18)),
                Theme.TextFaint, TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);

            foreach (string[] l in _lines)
            {
                if (y + lineH > Height - Theme.D(6)) break;
                int delta = int.Parse(l[3]);
                Color c = delta < 0 ? Theme.Good : delta > 0 ? Theme.Gold : Theme.TextDim;
                string change = delta == 0 ? "same" : (delta > 0 ? "+" : "") + delta;
                TextRenderer.DrawText(g, l[0], Theme.Body, new Point(x, y), Theme.TextDim, TextFormatFlags.NoPrefix);
                string nums = l[1] + "  →  " + l[2];
                Size cs = TextRenderer.MeasureText(g, change, Theme.BodyBold);
                Size ns = TextRenderer.MeasureText(g, nums, Theme.Body);
                TextRenderer.DrawText(g, change, Theme.BodyBold, new Point(x + w - cs.Width, y), c, TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, nums, Theme.Body, new Point(x + w - cs.Width - ns.Width - Theme.D(6), y), Theme.Text, TextFormatFlags.NoPrefix);
                y += lineH;
            }
        }
    }

    internal sealed class DashboardPage : Page
    {
        private readonly ScoreCard _score = new ScoreCard();
        private readonly ProgressCard _progress = new ProgressCard();
        private readonly StatCard _cpu = new StatCard(), _gpu = new StatCard(), _ram = new StatCard();
        private readonly StatCard _boot = new StatCard(), _disk = new StatCard(), _os = new StatCard();
        private readonly Sparkline _spark = new Sparkline();
        private readonly Card _actions = new Card();
        private readonly FlatButton _free, _restore, _revert;
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();
        private bool _loaded, _measuring;
        private long _idle0, _kern0, _user0;

        public DashboardPage(MainForm main) : base(main)
        {
            Title = "Dashboard";
            Sub = "Hold on, reading your hardware...";

            _cpu.Heading = "Processor";
            _gpu.Heading = "Graphics";
            _ram.Heading = "Memory";
            _boot.Heading = "Last boot";
            _disk.Heading = "System drive";
            _os.Heading = "Windows";
            _spark.Heading = "Live load";
            _actions.Heading = "Quick actions";
            _ram.BarColor = Theme.Gold;

            // a coloured icon on every card; with colourful categories each one
            // borrows the colour of the matching tweak category
            Icon(_score, "\uEC4A", Theme.Accent);
            Icon(_progress, "\uE81C", Theme.CategoryColor("New in Vekzy"));
            Icon(_cpu, "\uE9F5", Theme.CategoryColor("Latency"));
            Icon(_gpu, "\uE7F4", Theme.CategoryColor("Gaming"));
            Icon(_ram, "\uE950", Theme.CategoryColor("Memory"));
            Icon(_spark, "\uE9D9", Theme.Accent);
            Icon(_actions, "\uE945", Theme.CategoryColor("Power"));
            Icon(_boot, "\uE7E8", Theme.CategoryColor("Boot"));
            Icon(_disk, "\uEDA2", Theme.CategoryColor("Storage"));
            Icon(_os, "\uE770", Theme.CategoryColor("Network"));

            foreach (Control c in new Control[] { _score, _progress, _cpu, _gpu, _ram, _spark, _actions, _boot, _disk, _os })
                Controls.Add(c);

            _free = new FlatButton("Free up RAM now", false);
            _restore = new FlatButton("Make a restore point", false);
            _revert = new FlatButton("Undo everything", false);
            _revert.Danger = true;
            foreach (FlatButton b in new FlatButton[] { _free, _restore, _revert }) _actions.Controls.Add(b);

            _score.Go.Click += delegate { FullSend(); };
            _free.Click += delegate { FreeRam(); };
            // the Windows card opens Windows' own activation page
            _os.Cursor = Cursors.Hand;
            _os.Click += delegate
            {
                try { System.Diagnostics.Process.Start("ms-settings:activation"); } catch { }
            };
            _restore.Click += delegate { MakeRestorePoint(Main); };
            _revert.Click += delegate { UndoEverything(Main); };

            Main.StateChanged += delegate
            {
                UpdateScore();
                if (_loaded) MeasureProgress();
            };

            _timer.Interval = 1000;
            _timer.Tick += delegate { Sample(); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }

        public override void OnShown()
        {
            _timer.Start();
            if (_loaded) return;
            _loaded = true;
            Sample();
            UpdateScore();
            MeasureProgress();

            HardwareProfile hw = null;
            BootReport boot = null;
            int activated = -1;
            Main.Read(delegate
            {
                hw = Hardware.Scan();
                boot = BootTime.Read();
                activated = Activation.Status();
            }, delegate
            {
                if (hw != null)
                {
                    _cpu.Set(hw.CpuCores + " cores", Shorten(hw.CpuName) + "  -  " + hw.CpuThreads + " threads", -1);
                    GpuInfo gpu = hw.PrimaryGpu;
                    _gpu.Set(gpu == null ? "-" : Shorten(gpu.Name),
                        gpu == null ? "No GPU found" : (gpu.VramBytes > 0 ? Gb(gpu.VramBytes / 1073741824.0) + " VRAM  -  " : "") + "driver " + gpu.Driver, -1);
                    string lic = activated == 1 ? "Activated" : activated == 0 ? "Not activated - click to open activation settings" : "";
                    _os.Set(hw.OsBuild.Length > 0 ? "Build " + hw.OsBuild : "-", hw.OsCaption + (lic.Length > 0 ? "  -  " + lic : ""), -1);
                    if (activated == 0) _os.GlyphColor = Theme.Gold;
                    SetSub(Greeting() + "  -  " + (State.ReadOnly ? "My PC" : Environment.MachineName) + ", " + (hw.IsLaptop ? "laptop" : "desktop") + ", " +
                           hw.TotalRamGb + " GB RAM, " + hw.OsCaption);
                }
                if (boot != null)
                {
                    if (boot.LastSeconds > 0)
                        _boot.Set(Math.Round(boot.LastSeconds, 1) + " s", "That's " + boot.Verdict + ". Average " + boot.AverageSeconds + " s over " + boot.Samples.Count + " boots.", -1);
                    else
                        _boot.Set("-", "No boot history yet. Turn it on from the Boot time page.", -1);
                }
            });

            try
            {
                DriveInfo d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                double free = d.AvailableFreeSpace / 1073741824.0, total = d.TotalSize / 1073741824.0;
                _disk.Set(Gb(free) + " free", "of " + Gb(total) + " on " + d.Name.TrimEnd('\\'), 1 - free / total);
            }
            catch { }
        }

        private static void Icon(Card c, string glyph, Color color)
        {
            c.Glyph = glyph;
            c.GlyphColor = color;
        }

        // Screenshot runs (--snap) say "My PC" and a neutral greeting, so README
        // pictures never carry anyone's computer name or time of day.
        private static string Greeting()
        {
            if (State.ReadOnly) return "Welcome back";
            int h = DateTime.Now.Hour;
            return h < 5 ? "Up late" : h < 12 ? "Good morning" : h < 18 ? "Good afternoon" : "Good evening";
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) _timer.Stop();
        }

        private static string Shorten(string name)
        {
            string s = name ?? "";
            foreach (string junk in new string[] { "(R)", "(TM)", "(tm)", "CPU", "Processor", "with Radeon Graphics", "NVIDIA ", "GeForce " })
                s = s.Replace(junk, "");
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            int at = s.IndexOf(" @ ");
            if (at > 0) s = s.Substring(0, at);
            return s.Trim();
        }

        private void UpdateScore()
        {
            if (!Main.StatusKnown) { _score.Set(-1, "Checking your PC...", "Looking at which tweaks are already on.", false); return; }
            List<Tweak> picks = Presets.Picks(Main.Catalog);
            int on = picks.Count - Presets.Pending(Main, picks);
            double f = picks.Count == 0 ? 1 : on / (double)picks.Count;
            string verdict = f >= 0.999 ? "Fully tuned" : f >= 0.75 ? "Nearly there" : f >= 0.4 ? "Getting there" : "Plenty of room";
            string detail = on + " of " + picks.Count + " recommended tweaks are on. " +
                            (f >= 0.999 ? "Anything else is up to you, see Run tweaks." : "One click turns on the rest, and every one can be undone.");
            _score.Set(f, verdict, detail, f >= 0.999);
        }

        private void MeasureProgress()
        {
            if (_measuring) return;
            _measuring = true;
            SystemCounts before = null, now = null;
            Main.Read(delegate
            {
                now = Baseline.Measure();
                before = Baseline.Saved();
                if (before == null) { Baseline.Save(now); before = now; }
            }, delegate
            {
                _measuring = false;
                _progress.Set(before, now);
            });
        }

        // ---------------------------------------------------------- live numbers

        [StructLayout(LayoutKind.Sequential)]
        private struct FileTime { public uint Low, High; }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

        private static long L(FileTime f) { return ((long)f.High << 32) | f.Low; }

        private void Sample()
        {
            float cpu = 0;
            FileTime i, k, u;
            if (GetSystemTimes(out i, out k, out u))
            {
                long idle = L(i), kern = L(k), user = L(u);
                long di = idle - _idle0, dk = kern - _kern0, du = user - _user0;
                if (_kern0 != 0 && dk + du > 0) cpu = (float)((dk + du - di) * 100.0 / (dk + du));
                _idle0 = idle; _kern0 = kern; _user0 = user;
            }
            Memory.Snapshot m = Memory.Read();
            _spark.Push(Math.Max(0, cpu), m.LoadPercent);
            _ram.Set(Gb(m.UsedGb) + " used", "of " + Gb(m.TotalGb) + "  -  " + m.LoadPercent + "% load", m.LoadPercent / 100.0);
        }

        // ---------------------------------------------------------- actions

        private void FullSend()
        {
            // Picks only, and never the clean-up jobs: those delete things, so they
            // stay something you run on purpose from the Storage page.
            List<Tweak> picks = new List<Tweak>();
            foreach (Tweak t in Presets.Picks(Main.Catalog))
                if (!Main.IsOn(t)) picks.Add(t);

            if (picks.Count == 0)
            {
                Toast.Good(Main, "Fully tuned", "Every recommended tweak is already on.");
                return;
            }
            if (!Dialog.Ask(this, "Optimize now",
                    "This turns on " + picks.Count + " recommended tweaks.\n\n" +
                    "A restore point is made first, and every change can be switched back off one by one, or all at once from Backup & revert.",
                    "Optimize", "Not yet", false))
                return;
            Main.ApplyMany("Optimizing", picks, null);
        }

        private void FreeRam()
        {
            double before = Memory.Read().UsedGb, after = 0;
            int n = 0;
            Main.Run("Freeing up RAM", delegate
            {
                Memory.FlushModifiedList();
                Memory.PurgeStandbyList();
                n = Memory.TrimProcesses(null);
                after = Memory.Read().UsedGb;
            }, delegate
            {
                Toast.Good(Main, "RAM freed", before + " GB -> " + after + " GB in use, " + n + " apps trimmed. It refills as apps need it, which is normal.");
                Sample();
            });
        }

        internal static void MakeRestorePoint(MainForm main)
        {
            string msg = "";
            bool ok = false;
            main.Run("Making a restore point", delegate { ok = RestorePoint.Create(out msg); }, delegate
            {
                if (ok) Toast.Good(main, "Restore point made", "If anything ever goes sideways, roll back from System Restore.");
                else Dialog.Warn(main, "No restore point", "Windows wouldn't make one (System Restore may be off by policy). A registry backup was still saved.\n\n" + msg);
            });
        }

        internal static void UndoEverything(MainForm main)
        {
            if (!Dialog.Ask(main, "Undo everything",
                    "Put every setting VekzyTweaks changed back the way it was?\n\n" +
                    "Settings that were already like that before you used the app are left alone. Cleaned-up files stay deleted.",
                    "Undo everything", "Cancel", true))
                return;
            main.RevertMany("Undoing everything", main.Catalog, null);
        }

        // ---------------------------------------------------------- layout

        protected override void DoLayout()
        {
            int w = Width;
            int y = Top0;

            // row 1: score ring on the left, a 2x2 grid of facts on the right
            int hA = Theme.D(236);
            int scoreW = Math.Max(Theme.D(380), (int)((w - Gap) * 0.38));
            _score.SetBounds(0, y, scoreW, hA);
            int gx = scoreW + Gap, gw = w - gx;
            int cw = (gw - Gap) / 2, ch = (hA - Gap) / 2;
            _cpu.SetBounds(gx, y, cw, ch);
            _gpu.SetBounds(gx + cw + Gap, y, gw - cw - Gap, ch);
            _ram.SetBounds(gx, y + ch + Gap, cw, hA - ch - Gap);
            _progress.SetBounds(gx + cw + Gap, y + ch + Gap, gw - cw - Gap, hA - ch - Gap);
            y += hA + Gap;

            // row 3 only shows when there's room for it; on a small window the
            // graph and actions matter more than the boot/disk/Windows cards
            int hC = Theme.D(116);
            int minB = Theme.D(190);
            bool rowC = Height - y - minB - Gap >= hC;
            int hB = rowC ? Height - y - hC - Gap : Math.Max(minB, Height - y);
            _spark.SetBounds(0, y, w - scoreW - Gap, hB);
            _actions.SetBounds(w - scoreW, y, scoreW, hB);
            int by = Theme.D(44);
            foreach (FlatButton b in new FlatButton[] { _free, _restore, _revert })
            {
                b.SetBounds(Theme.D(16), by, scoreW - Theme.D(32), Theme.D(38));
                by += Theme.D(46);
            }
            y += hB + Gap;

            _boot.Visible = _disk.Visible = _os.Visible = rowC;
            int tw = (w - Gap * 2) / 3;
            _boot.SetBounds(0, y, tw, hC);
            _disk.SetBounds(tw + Gap, y, tw, hC);
            _os.SetBounds((tw + Gap) * 2, y, w - (tw + Gap) * 2, hC);
        }
    }
}
