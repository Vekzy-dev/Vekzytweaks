using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// The app window: sidebar on the left, the current page on the right, a
    /// status strip along the bottom. Pages live in Pages.cs.
    ///
    /// Anything that changes the system goes through one worker thread, one job
    /// at a time. Two powercfg calls racing each other, or a revert landing in
    /// the middle of an apply, is exactly the kind of bug you don't want in a
    /// tool like this.
    /// </summary>
    internal sealed class MainForm : Form
    {
        public const string Version = "3.3.0";

        public readonly List<Tweak> Catalog;
        private readonly Dictionary<string, Tweak> _byId = new Dictionary<string, Tweak>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, bool> _applied = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private bool _statusKnown;
        private bool _rebootNeeded;
        private bool _restoreChecked;

        private readonly Panel _sidebar = new Panel();
        private readonly Panel _host = new Panel();
        private readonly Panel _statusBar = new Panel();
        private readonly ThinProgress _progress = new ThinProgress();
        private readonly Label _status = new Label();
        private readonly LinkLabel _reboot = new LinkLabel();
        private readonly List<NavButton> _nav = new List<NavButton>();
        private readonly List<Page> _pages = new List<Page>();
        private Page _current;

        // the worker
        private readonly Queue<Job> _jobs = new Queue<Job>();
        private readonly object _gate = new object();
        private readonly Thread _worker;
        private int _pending;

        private sealed class Job
        {
            public string Label;
            public Action Work;
            public Action Done;
        }

        /// <summary>Raised on the UI thread whenever a tweak's on/off state changes.</summary>
        public event Action StateChanged;

        public MainForm(List<Tweak> catalog)
        {
            Catalog = catalog;
            foreach (Tweak t in catalog) _byId[t.Id] = t;

            Text = "VekzyTweaks";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Theme.AppIcon();

            // Size to the screen we're on: 1320x840 at 100%, never bigger than
            // the working area (a 1080p laptop at 150% only has ~1280x700 to give).
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            MinimumSize = new Size(Math.Min(Theme.D(1060), wa.Width), Math.Min(Theme.D(660), wa.Height));
            Size = new Size(Math.Min(Theme.D(1320), wa.Width), Math.Min(Theme.D(840), wa.Height));

            BuildChrome();

            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Name = "vekzy-worker";
            _worker.Start();

            AddPage(new DashboardPage(this), "\uE80F", "Dashboard", "");
            AddPage(new RunPage(this), "\uE768", "Run tweaks", "");
            AddPage(new TweaksPage(this), "\uE945", "All tweaks", "");
            AddPage(new TunePage(this), "\uEC4A", "AI Tune", "");
            AddPage(new MemoryPage(this), "\uE950", "Memory", "");
            AddPage(new StartupPage(this), "\uE7B5", "Startup apps", "");
            AddPage(new StoragePage(this), "\uEDA2", "Storage", "");
            AddPage(new DriversPage(this), "\uE896", "Drivers", "NEW");
            AddPage(new ProcessesPage(this), "\uE9D9", "Processes", "");
            AddPage(new BootPage(this), "\uE7E8", "Boot time", "");
            AddPage(new SafetyPage(this), "\uE7A7", "Backup & revert", "");
            AddPage(new AppearancePage(this), "\uE790", "Appearance", "NEW");

            Show(_pages[0]);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(this);
        }

        protected override void OnLoad(EventArgs e)
        {
            // start invisible and fade in, so the intro hands over smoothly
            // instead of a window popping up fully drawn a beat later
            if (!State.ReadOnly)
            {
                Opacity = 0;
                CenterOnScreen(this, Theme.D(1320), Theme.D(840));
            }
            base.OnLoad(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (Opacity < 1)
            {
                System.Windows.Forms.Timer fade = new System.Windows.Forms.Timer();
                fade.Interval = 15;
                fade.Tick += delegate
                {
                    Opacity = Math.Min(1, Opacity + 0.07);
                    if (Opacity >= 1) { fade.Stop(); fade.Dispose(); }
                };
                fade.Start();
            }
            if (Theme.Current.Artwork == "Bloom")
                BeginInvoke(new MethodInvoker(delegate { Artwork.Prepare(); _sidebar.Invalidate(); }));
            // Started here rather than in the constructor: results are posted back
            // to the window, and before it has a handle they'd be dropped.
            ScanAll();

            if (!State.ReadOnly && State.GetBool("ui.updatecheck", true))
            {
                string newer = null;
                Read(delegate { newer = UpdateCheck.NewerThan(Version); }, delegate
                {
                    if (newer == null) return;
                    Toast.Show(this, "Update available: " + newer,
                        "You're on v" + Version + ". Click here to open the download page.", Theme.Good,
                        delegate
                        {
                            try { System.Diagnostics.Process.Start(UpdateCheck.ReleasesPage); }
                            catch (Exception ex) { Logger.Warn("open releases page: " + ex.Message); }
                        });
                });
            }
        }

        /// <summary>
        /// Puts a window in the middle of the monitor the mouse is on, sized to fit
        /// it. Done by hand because "CenterScreen" kept landing the window in the
        /// bottom-right corner on multi-monitor and high-DPI setups.
        /// </summary>
        public static void CenterOnScreen(Form f, int wantW, int wantH)
        {
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int w = Math.Min(wantW, wa.Width), h = Math.Min(wantH, wa.Height);
            f.StartPosition = FormStartPosition.Manual;
            f.Bounds = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);
        }

        private static Colors ThemeColors()
        {
            Colors c = new Colors();
            c.Accent = Theme.Accent; c.Soft = Theme.AccentSoft; c.Deep = Theme.AccentDeep;
            c.Bg = Theme.Bg; c.Sidebar = Theme.Sidebar; c.Card = Theme.Card; c.CardHover = Theme.CardHover;
            c.Line = Theme.Line; c.Selected = Theme.CardSelected;
            return c;
        }

        public Tweak Find(string id)
        {
            Tweak t;
            return _byId.TryGetValue(id, out t) ? t : null;
        }

        // ================================================================ layout

        private void BuildChrome()
        {
            _sidebar.Dock = DockStyle.Left;
            _sidebar.Width = Theme.D(232);
            _sidebar.BackColor = Theme.Sidebar;
            _sidebar.Paint += PaintSidebar;
            _sidebar.Resize += delegate { _sidebar.Invalidate(); };

            _statusBar.Dock = DockStyle.Bottom;
            _statusBar.Height = Theme.D(30);
            _statusBar.BackColor = Theme.Sidebar;

            _progress.Dock = DockStyle.Top;
            _progress.Fraction = -1;

            _status.Dock = DockStyle.Fill;
            _status.ForeColor = Theme.TextDim;
            _status.Font = Theme.Small;
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.Padding = new Padding(Theme.D(14), 0, 0, 0);
            _status.UseMnemonic = false;
            _status.AutoEllipsis = true;
            _status.Text = "Checking what's already on...";

            _reboot.Dock = DockStyle.Right;
            _reboot.Width = Theme.D(260);
            _reboot.TextAlign = ContentAlignment.MiddleRight;
            _reboot.Padding = new Padding(0, 0, Theme.D(14), 0);
            _reboot.Font = Theme.Small;
            _reboot.LinkColor = Theme.Gold;
            _reboot.ActiveLinkColor = Theme.AccentSoft;
            _reboot.LinkBehavior = LinkBehavior.HoverUnderline;
            _reboot.Text = "Restart to finish - restart now";
            _reboot.Visible = false;
            _reboot.LinkClicked += delegate { AskReboot(); };

            _statusBar.Controls.Add(_status);
            _statusBar.Controls.Add(_reboot);
            _statusBar.Controls.Add(_progress);

            _host.Dock = DockStyle.Fill;
            _host.BackColor = Theme.Bg;
            _host.Padding = new Padding(Theme.D(28), Theme.D(22), Theme.D(28), Theme.D(16));

            Controls.Add(_host);
            Controls.Add(_sidebar);
            Controls.Add(_statusBar);
        }

        private void PaintSidebar(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            // The logo is painted, not loaded, so it takes on your accent colour.
            Theme.DrawFlower(g, new RectangleF(Theme.D(18), Theme.D(16), Theme.D(48), Theme.D(48)),
                Theme.Accent, Theme.AccentSoft, Theme.AccentDeep, 255);

            // Artwork under the menu (the intro's bloom, the painted flower, or
            // nothing), only in the space the menu doesn't use.
            if (_nav.Count > 0)
            {
                int top = _nav[_nav.Count - 1].Bottom + Theme.D(12);
                if (_sidebar.Height - top > Theme.D(110))
                {
                    Region keep = g.Clip;
                    g.SetClip(new Rectangle(0, top, _sidebar.Width, _sidebar.Height - top));
                    if (Theme.Current.Glow)
                        Theme.Glow(g, new RectangleF(-_sidebar.Width * 0.4f, _sidebar.Height - _sidebar.Width * 0.95f, _sidebar.Width * 1.6f, _sidebar.Width * 1.25f), Theme.Accent, 30);
                    bool bloom = Theme.Current.Artwork == "Bloom";
                    float size = _sidebar.Width * (bloom ? 1.05f : 1.25f);
                    RectangleF art = bloom
                        ? new RectangleF(_sidebar.Width - size + Theme.D(10), _sidebar.Height - size * 0.9f, size, size * 0.9f)
                        : new RectangleF(_sidebar.Width - size * 0.62f, _sidebar.Height - size * 0.58f, size, size);
                    Artwork.Draw(g, art, Theme.Current, ThemeColors(), bloom ? 120 : 26);
                    g.Clip = keep;
                }
            }
            int tx = Theme.D(76);
            TextRenderer.DrawText(g, "Vekzy", Theme.Heading, new Point(tx, Theme.D(20)), Theme.Text, TextFormatFlags.NoPadding);
            Size s = TextRenderer.MeasureText(g, "Vekzy", Theme.Heading, Size.Empty, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "Tweaks", Theme.Heading, new Point(tx + s.Width, Theme.D(20)), Theme.Accent, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "v" + Version, Theme.Small, new Point(tx + Theme.D(2), Theme.D(44)), Theme.TextFaint);
        }

        private void AddPage(Page page, string glyph, string title, string badge)
        {
            NavButton b = new NavButton(glyph, title);
            b.Badge = badge;
            b.Width = _sidebar.Width;
            b.Top = Theme.D(84) + _nav.Count * Theme.D(42);
            b.Left = 0;
            b.Click += delegate { Show(page); };
            _sidebar.Controls.Add(b);
            _nav.Add(b);

            page.Dock = DockStyle.Fill;
            page.Visible = false;
            _host.Controls.Add(page);
            _pages.Add(page);
        }

        public void Show(Page page)
        {
            if (_current == page) return;
            for (int i = 0; i < _pages.Count; i++) _nav[i].Active = _pages[i] == page;
            if (_current != null) _current.Visible = false;
            _current = page;
            page.Visible = true;
            page.OnShown();
        }

        public T ShowPage<T>() where T : Page
        {
            for (int i = 0; i < _pages.Count; i++)
                if (_pages[i] is T) { Show(_pages[i]); return (T)_pages[i]; }
            return null;
        }

        // ================================================================ worker

        private void WorkerLoop()
        {
            while (true)
            {
                Job job;
                lock (_gate)
                {
                    while (_jobs.Count == 0) Monitor.Wait(_gate);
                    job = _jobs.Dequeue();
                }

                SetStatus(job.Label + "...");
                try { job.Work(); }
                catch (Exception ex)
                {
                    Logger.Fail(job.Label + ": " + ex.Message);
                    SetStatus(job.Label + " failed: " + ex.Message);
                }
                Interlocked.Decrement(ref _pending);
                if (job.Done != null) Ui(job.Done);
            }
        }

        /// <summary>Queue a job. Work runs on the worker, Done back on the UI thread.</summary>
        public void Run(string label, Action work, Action done)
        {
            Interlocked.Increment(ref _pending);
            lock (_gate)
            {
                Job j = new Job();
                j.Label = label;
                j.Work = work;
                j.Done = done;
                _jobs.Enqueue(j);
                Monitor.Pulse(_gate);
            }
        }

        /// <summary>Same as Run but for read-only stuff that doesn't need to wait in line.</summary>
        public void Read(Action work, Action done)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { work(); }
                catch (Exception ex) { Logger.Warn("read: " + ex.Message); }
                if (done != null) Ui(done);
            });
        }

        public bool Busy
        {
            get { return Thread.VolatileRead(ref _pending) > 0; }
        }

        public void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        public void SetStatus(string text)
        {
            Ui(delegate { _status.Text = text; });
        }

        private void SetProgress(double f)
        {
            Ui(delegate { _progress.Fraction = f; });
        }

        // ================================================================ tweak state

        public bool StatusKnown { get { return _statusKnown; } }

        public bool IsOn(Tweak t)
        {
            bool v;
            return _applied.TryGetValue(t.Id, out v) && v;
        }

        public int OnCount
        {
            get
            {
                int n = 0;
                foreach (Tweak t in Catalog) if (!t.OneShot && IsOn(t)) n++;
                return n;
            }
        }

        public int ToggleableCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Catalog.Count; i++) if (!Catalog[i].OneShot) n++;
                return n;
            }
        }

        /// <summary>
        /// Probes every tweak. Some probes shell out to powercfg or bcdedit, so this
        /// takes a few seconds and runs on the worker.
        /// </summary>
        public void ScanAll()
        {
            Dictionary<string, bool> fresh = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            Run("Checking what's already on", delegate
            {
                for (int i = 0; i < Catalog.Count; i++)
                {
                    fresh[Catalog[i].Id] = Catalog[i].IsApplied();
                    if (i % 8 == 0) SetProgress(i / (double)Catalog.Count);
                }
                SetProgress(-1);
            }, delegate
            {
                _applied.Clear();
                foreach (KeyValuePair<string, bool> kv in fresh) _applied[kv.Key] = kv.Value;
                _statusKnown = true;
                _status.Text = OnCount + " of " + ToggleableCount + " tweaks are on. Ready.";
                FireChanged();
            });
        }

        private void FireChanged()
        {
            if (StateChanged != null) StateChanged();
        }

        /// <summary>
        /// The one place a single tweak gets switched. Asks first when the tweak
        /// has a real downside or clashes with something already on, makes a
        /// restore point before the first change of the session, then reports
        /// back through done(succeeded).
        /// </summary>
        public void Toggle(Tweak t, bool on, Action<bool> done)
        {
            if (!on && !t.OneShot && !Engine.AppliedByUs(t))
            {
                Dialog.Tell(this, "Nothing to undo",
                    "\"" + t.Name + "\" was already set this way before VekzyTweaks touched it, so there's no saved value to go back to.\n\n" +
                    "Windows (or another tool) set it like this. If you want it different, change it in Windows Settings.");
                if (done != null) done(false);
                return;
            }

            List<Tweak> clash = null;
            if (on)
            {
                if (!Confirm(t)) { if (done != null) done(false); return; }
                clash = Clashes(t);
                if (clash.Count > 0 && !ConfirmClash(t, clash)) { if (done != null) done(false); return; }
            }

            EnsureRestorePoint();
            ApplyReport report = new ApplyReport();
            bool now = false;
            string verb = t.OneShot ? "Running" : (on ? "Turning on" : "Turning off");
            List<Tweak> undoFirst = clash;
            Dictionary<string, bool> clashNow = new Dictionary<string, bool>();

            Run(verb + " " + t.Name, delegate
            {
                if (undoFirst != null)
                    foreach (Tweak c in undoFirst)
                    {
                        Engine.Revert(c, report);
                        clashNow[c.Id] = c.IsApplied();
                    }
                if (on) Engine.Apply(t, report);
                else Engine.Revert(t, report);
                now = t.IsApplied();
            }, delegate
            {
                _applied[t.Id] = now;
                foreach (KeyValuePair<string, bool> kv in clashNow) _applied[kv.Key] = kv.Value;
                if (report.RebootNeeded) MarkReboot();
                if (report.Failed > 0)
                {
                    _status.Text = "Couldn't change \"" + t.Name + "\".";
                    Dialog.Warn(this, "That didn't go through",
                        string.Join("\n", report.Failures.ToArray()) + "\n\nNothing else was changed. The details are in the log.");
                }
                else if (t.OneShot)
                {
                    _status.Text = "Done: " + t.Name;
                    Toast.Good(this, "Done", t.Name);
                }
                else
                {
                    _status.Text = (now ? "On: " : "Off: ") + t.Name + (t.NeedsReboot ? "  (takes effect after a restart)" : "");
                    if (ShowsAfterExplorer(t))
                        Toast.Show(this, now ? "Turned on" : "Turned off", t.Name + "\nClick here to restart Explorer and see it.",
                            now ? Theme.Good : Theme.Accent, delegate { RestartExplorer(); });
                    else if (now) Toast.Good(this, "Turned on", t.Name + (t.NeedsReboot ? "\nTakes effect after a restart." : ""));
                    else Toast.Info(this, "Turned off", t.Name + " is back to how it was.");
                }
                FireChanged();
                if (done != null) done(report.Failed == 0);
            });
        }

        /// <summary>Taskbar, Explorer and visual tweaks only show once Explorer reloads.</summary>
        public static bool ShowsAfterExplorer(Tweak t)
        {
            return !t.OneShot && !t.NeedsReboot &&
                   (t.Category == VekzyTweaks.Catalog.CatTaskbar || t.Category == VekzyTweaks.Catalog.CatExplorer ||
                    t.Category == VekzyTweaks.Catalog.CatVisual);
        }

        /// <summary>
        /// Restarts the Windows shell. If Windows doesn't bring it back on its own,
        /// it's started with normal user rights: launching it straight from this
        /// elevated app would give you an admin desktop.
        /// </summary>
        public void RestartExplorer()
        {
            Run("Restarting Explorer", delegate
            {
                foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName("explorer"))
                {
                    try { p.Kill(); p.WaitForExit(5000); } catch { }
                    finally { p.Dispose(); }
                }
                Thread.Sleep(2500);
                if (System.Diagnostics.Process.GetProcessesByName("explorer").Length == 0)
                    Shell.Run("runas.exe", "/trustlevel:0x20000 explorer.exe", 10000);
            }, delegate { Toast.Good(this, "Explorer restarted", "Taskbar and Explorer changes are showing now."); });
        }

        /// <summary>Tweaks that are on right now and contradict t.</summary>
        public List<Tweak> Clashes(Tweak t)
        {
            List<Tweak> list = new List<Tweak>();
            foreach (string id in t.Conflicts)
            {
                Tweak c = Find(id);
                if (c != null && IsOn(c)) list.Add(c);
            }
            return list;
        }

        private bool ConfirmClash(Tweak t, List<Tweak> clash)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("\"").Append(t.Name).Append("\" contradicts what's already on:\n\n");
            foreach (Tweak c in clash) sb.Append("   - ").Append(c.Name).Append('\n');
            sb.Append("\nThose would be switched off first (if VekzyTweaks turned them on). Carry on?");
            return Dialog.Ask(this, "These two don't mix", sb.ToString(), "Switch and continue", "Cancel", false);
        }

        private bool Confirm(Tweak t)
        {
            if (t.Irreversible)
                return Dialog.Ask(this, t.Name, t.Breaks + "\n\nThis one can't be undone.", "Go ahead", "Cancel", true);
            if (t.LowersSecurity)
                return Dialog.Ask(this, t.Name,
                    "This switches off a security feature.\n\nWhat you give up: " + t.Breaks +
                    "\n\nOnly do this if you know why you want it. You can switch it back on any time.",
                    "Turn it off anyway", "Cancel", true);
            if (t.Risk == Risk.Aggressive && !t.OneShot)
                return Dialog.Ask(this, t.Name,
                    "What you give up: " + t.Breaks + "\n\nYou can switch it back off any time.",
                    "Turn it on", "Cancel", false);
            return true;
        }

        /// <summary>Queues a restore point before the first change, once per session.</summary>
        public void EnsureRestorePoint()
        {
            if (_restoreChecked) return;
            _restoreChecked = true;
            if (!State.GetBool("ui.autorestore", true)) return;
            Run("Making a restore point first (only happens once)", delegate
            {
                if (RestorePoint.Exists()) return;
                string msg;
                RestorePoint.Create(out msg);
            }, null);
        }

        // ================================================================ batches

        /// <summary>
        /// Applies or reverts a list, one at a time, with a progress bar and a
        /// summary at the end. Conflicting pairs inside the list are resolved by
        /// keeping whichever comes first.
        /// </summary>
        public void RunBatch(string label, List<Tweak> list, bool revert, Action done)
        {
            if (!revert) EnsureRestorePoint();

            List<Tweak> work = new List<Tweak>(list);
            List<string> dropped = new List<string>();
            if (!revert)
            {
                HashSet<string> chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<Tweak> clean = new List<Tweak>();
                foreach (Tweak t in work)
                {
                    bool clashes = false;
                    foreach (string c in t.Conflicts)
                        if (chosen.Contains(c) || (Find(c) != null && IsOn(Find(c)))) clashes = true;
                    if (clashes) { dropped.Add(t.Name); continue; }
                    chosen.Add(t.Id);
                    clean.Add(t);
                }
                work = clean;
            }

            ApplyReport report = new ApplyReport();
            Dictionary<string, bool> after = new Dictionary<string, bool>();
            Run(label, delegate
            {
                for (int i = 0; i < work.Count; i++)
                {
                    Tweak t = work[i];
                    SetStatus(label + "  " + (i + 1) + " / " + work.Count + "  -  " + t.Name);
                    SetProgress(i / (double)Math.Max(1, work.Count));
                    if (revert) Engine.Revert(t, report);
                    else if (t.IsApplied() && !t.OneShot) report.Skipped++;
                    else Engine.Apply(t, report);
                    after[t.Id] = t.IsApplied();
                }
                SetProgress(-1);
            }, delegate
            {
                foreach (KeyValuePair<string, bool> kv in after) _applied[kv.Key] = kv.Value;
                if (report.RebootNeeded) MarkReboot();
                FireChanged();
                _status.Text = label + " done.";

                StringBuilder sb = new StringBuilder();
                sb.Append(revert ? "Put back: " : "Changed: ").Append(report.Applied)
                  .Append("\nAlready that way: ").Append(report.Skipped);
                if (report.Failed > 0) sb.Append("\nFailed: ").Append(report.Failed);
                if (report.RebootNeeded) sb.Append("\n\nSome of these only kick in after a restart.");
                if (dropped.Count > 0)
                    sb.Append("\n\nLeft out because they clash with something else on the list or already on:\n   - ")
                      .Append(string.Join("\n   - ", dropped.ToArray()));
                if (report.Failures.Count > 0)
                    sb.Append("\n\nWhat failed:\n   - ").Append(string.Join("\n   - ", report.Failures.ToArray()));

                if (report.Failed > 0) Dialog.Warn(this, label + " finished with problems", sb.ToString());
                else if (dropped.Count > 0) Dialog.Tell(this, label + " done", sb.ToString());
                else
                {
                    bool shell = false;
                    foreach (Tweak t in work) if (ShowsAfterExplorer(t)) shell = true;
                    string body = (revert ? "Put back: " : "Changed: ") + report.Applied + ", already that way: " + report.Skipped +
                                  (report.RebootNeeded ? ".\nSome of it needs a restart." : ".");
                    if (shell) Toast.Show(this, label + " done", body + "\nClick here to restart Explorer for the taskbar changes.",
                        Theme.Good, delegate { RestartExplorer(); });
                    else Toast.Good(this, label + " done", body);
                }
                if (done != null) done();
            });
        }

        public void ApplyMany(string label, List<Tweak> list, Action done)
        {
            RunBatch(label, list, false, done);
        }

        public void RevertMany(string label, List<Tweak> list, Action done)
        {
            RunBatch(label, list, true, done);
        }

        // ================================================================ screenshots

        /// <summary>
        /// --snap mode: once the status scan is done, render every page to a PNG
        /// and quit. Read-only, used for the README and for checking layouts.
        /// </summary>
        public void SnapAllPages(string dir)
        {
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 500;
            int page = -1, wait = 0;
            t.Tick += delegate
            {
                if (!_statusKnown && wait++ < 120) return;
                if (page >= 0)
                {
                    using (Bitmap b = new Bitmap(ClientSize.Width, ClientSize.Height))
                    {
                        DrawToBitmap(b, new Rectangle(Point.Empty, ClientSize));
                        b.Save(System.IO.Path.Combine(dir, (page + 1).ToString("00") + "-" + _nav[page].Text.Replace(' ', '-').Replace("&", "and") + ".png"));
                    }
                }
                page++;
                if (page >= _pages.Count) { t.Stop(); Close(); return; }
                Show(_pages[page]);
                t.Interval = 4000;   // give the page's own background read time to land
            };
            t.Start();
        }

        // ================================================================ keyboard

        /// <summary>
        /// Ctrl+1..9 / Ctrl+0 jump between pages, Ctrl+F jumps to the search box,
        /// F5 re-checks what's on.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if ((keyData & Keys.Control) == Keys.Control && (keyData & (Keys.Alt | Keys.Shift)) == 0)
            {
                if (key >= Keys.D1 && key <= Keys.D9 && key - Keys.D1 < _pages.Count) { Show(_pages[key - Keys.D1]); return true; }
                if (key == Keys.D0 && _pages.Count >= 10) { Show(_pages[9]); return true; }
                if (key == Keys.F && _current != null && _current.FocusSearch()) return true;
            }
            if (keyData == Keys.F5) { ScanAll(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Start a fresh copy (no intro) and close this one. Used after appearance changes.</summary>
        public void RestartApp()
        {
            if (Busy)
            {
                Toast.Warn(this, "Hang on", "Something is still being applied. Try again in a moment.");
                return;
            }
            State.Save();
            try
            {
                System.Diagnostics.Process.Start(Application.ExecutablePath, "--no-intro");
                Close();
            }
            catch (Exception ex) { Dialog.Warn(this, "Couldn't restart", ex.Message); }
        }

        // ================================================================ reboot

        public void MarkReboot()
        {
            _rebootNeeded = true;
            _reboot.Visible = true;
        }

        public bool RebootNeeded { get { return _rebootNeeded; } }

        public void AskReboot()
        {
            if (Dialog.Ask(this, "Restart now?", "Save anything you have open first. Windows restarts in 5 seconds.", "Restart", "Not now", false))
                Shell.Run("shutdown.exe", "/r /t 5 /c \"VekzyTweaks: restarting to finish applying changes\"", 10000);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (Busy && e.CloseReason == CloseReason.UserClosing)
            {
                if (!Dialog.Ask(this, "Still working",
                        "Something is still being applied. Closing now could leave it half done.", "Close anyway", "Keep it open", true))
                {
                    e.Cancel = true;
                    return;
                }
            }
            State.Save();
            base.OnFormClosing(e);
        }
    }
}
