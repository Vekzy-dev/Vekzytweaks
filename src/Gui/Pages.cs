using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    // =================================================================== base

    /// <summary>A page in the main window. Draws its own title and subtitle.</summary>
    internal abstract class Page : UserControl
    {
        protected readonly MainForm Main;
        protected string Title = "";
        protected string Sub = "";
        protected static readonly int Top0 = Theme.D(78);      // where content starts under the header
        protected static readonly int Gap = Theme.D(14);

        protected Page(MainForm main)
        {
            Main = main;
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            Resize += delegate { DoLayout(); };
        }

        public virtual void OnShown() { }

        /// <summary>Ctrl+F lands here. Pages with a search box focus it and return true.</summary>
        public virtual bool FocusSearch() { return false; }

        protected virtual void DoLayout() { }

        protected void SetSub(string text)
        {
            Sub = text;
            Invalidate(new Rectangle(0, 0, Width, Top0));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Theme.Current.Glow)
            {
                // two soft blobs of colour behind the title; they fade out before
                // the content starts so nothing below gets tinted
                // kept inside the page on every side, so it never shows a hard edge
                Theme.Glow(e.Graphics, new RectangleF(Width * 0.48f, -Top0 * 0.12f, Width * 0.56f, Top0 * 1.15f), Theme.Accent, 40);
                Theme.Glow(e.Graphics, new RectangleF(Width * 0.30f, -Top0 * 0.05f, Width * 0.30f, Top0 * 0.95f), Theme.Gold, 14);
            }
            Size th = TextRenderer.MeasureText(e.Graphics, "Ag", Theme.Title, Size.Empty, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(e.Graphics, Title, Theme.Title, new Point(-Theme.D(2), 0), Theme.Text, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(e.Graphics, Sub, Theme.Body, new Rectangle(0, th.Height + Theme.D(4), Width, Theme.D(24)), Theme.TextDim,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        protected FlatButton Button(string text, bool primary, EventHandler click)
        {
            FlatButton b = new FlatButton(text, primary);
            b.Click += click;
            Controls.Add(b);
            return b;
        }

        /// <summary>Lays buttons out right-to-left from the right edge, at the given y.</summary>
        protected void RightAlign(int y, params Control[] items)
        {
            int x = Width;
            for (int i = items.Length - 1; i >= 0; i--)
            {
                x -= items[i].Width;
                items[i].Location = new Point(x, y);
                x -= Theme.D(8);
            }
        }

        // ------------------------------------------------------- shared tweak rows

        protected static Row RowFor(MainForm main, Tweak t)
        {
            Row r = new Row();
            r.Title = t.Name;
            r.Subtitle = t.What;
            r.Tag = t;
            r.Glyph = Theme.CategoryGlyph(t.Category);
            r.GlyphColor = t.LowersSecurity ? Theme.Bad : Theme.CategoryColor(t.Category);
            r.Mode = t.OneShot ? RowMode.Button : RowMode.Switch;
            r.ButtonText = "Run";
            r.On = main.IsOn(t);
            r.Locked = t.Irreversible && !t.OneShot;
            r.Disabled = !main.StatusKnown && !t.OneShot;
            r.Badge(t.Risk == Risk.Safe ? "SAFE" : t.Risk == Risk.Moderate ? "TRADE-OFF" : "AGGRESSIVE", Theme.RiskColor(t.Risk));
            if (t.Recommended && !t.OneShot) r.Badge("PICK", Theme.AccentSoft);
            if (t.NeedsReboot) r.Badge("RESTART", Theme.TextDim);
            if (t.Irreversible) r.Badge("PERMANENT", Theme.Bad);
            if (t.LowersSecurity) r.Badge("LOWERS SECURITY", Theme.Bad);
            if (CatalogVekzy.Ids.Contains(t.Id)) r.Badge("NEW", Theme.Gold);
            return r;
        }

        /// <summary>Wires a SwitchList so its tweak rows flip through MainForm.Toggle.</summary>
        protected static void BindTweaks(MainForm main, SwitchList list)
        {
            Action<Row> flip = delegate(Row r)
            {
                Tweak t = r.Tag as Tweak;
                if (t == null) return;
                r.Busy = true;
                list.Invalidate();
                main.Toggle(t, t.OneShot || !r.On, delegate(bool ok)
                {
                    r.Busy = false;
                    r.On = main.IsOn(t);
                    list.Invalidate();
                });
            };
            list.Toggled += flip;
            list.Clicked += flip;
            main.StateChanged += delegate
            {
                foreach (Row r in list.Rows)
                {
                    Tweak t = r.Tag as Tweak;
                    if (t == null || r.Busy) continue;
                    r.On = main.IsOn(t);
                    r.Disabled = !main.StatusKnown && !t.OneShot;
                }
                list.Invalidate();
            };
        }

        protected static string Gb(double gb)
        {
            return gb >= 10 ? Math.Round(gb).ToString() + " GB" : Math.Round(gb, 1).ToString() + " GB";
        }

        protected static string SizeText(long bytes)
        {
            if (bytes <= 0) return "-";
            double mb = bytes / 1048576.0;
            return mb >= 1024 ? Math.Round(mb / 1024, 2) + " GB" : Math.Round(mb) + " MB";
        }
    }

    // =================================================================== detail pane

    /// <summary>The right-hand panel on the Tweaks page: everything about one tweak.</summary>
    internal sealed class DetailPane : Card
    {
        private Tweak _t;

        public DetailPane()
        {
            Heading = "Details";
        }

        public void Show(Tweak t)
        {
            _t = t;
            Invalidate();
        }

        protected override void PaintBody(Graphics g)
        {
            int x = Theme.D(18), w = Width - Theme.D(36), y = Theme.D(42);
            if (_t == null)
            {
                TextRenderer.DrawText(g, "Click a tweak to see exactly what it changes, why it helps, and what you give up.",
                    Theme.Body, new Rectangle(x, y, w, Theme.D(80)), Theme.TextDim, TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
                return;
            }

            y = Block(g, _t.Name, Theme.Heading, Theme.Text, x, y, w) + Theme.D(6);
            int bx = x;
            bx += Theme.Badge(g, _t.Risk == Risk.Safe ? "SAFE" : _t.Risk == Risk.Moderate ? "TRADE-OFF" : "AGGRESSIVE",
                Theme.RiskColor(_t.Risk), bx, y) + Theme.D(4);
            bx += Theme.Badge(g, _t.Category.ToUpperInvariant(), Theme.TextDim, bx, y) + Theme.D(4);
            if (_t.NeedsReboot) Theme.Badge(g, "RESTART", Theme.TextDim, bx, y);
            y += Theme.D(28);

            y = Section(g, "WHAT IT DOES", _t.What, Theme.Text, x, y, w);
            y = Section(g, "WHY IT HELPS", _t.Why, Theme.Text, x, y, w);
            y = Section(g, "WHAT YOU GIVE UP", _t.Breaks.Length > 0 ? _t.Breaks : "Nothing.", Theme.Gold, x, y, w);
            if (_t.LowersSecurity)
                y = Section(g, "SECURITY", "This switches off protection. Never included in bulk runs unless you ask.", Theme.Bad, x, y, w);
            if (_t.Conflicts.Count > 0)
                y = Section(g, "DOESN'T MIX WITH", string.Join(", ", (_t.ConflictNames.Count > 0 ? _t.ConflictNames : _t.Conflicts).ToArray()), Theme.AccentSoft, x, y, w);

            if (_t.Ops.Count > 0 && y < Height - Theme.D(60))
            {
                StringBuilder sb = new StringBuilder();
                const int shown = 8;   // a count, not a size: don't DPI-scale it
                for (int i = 0; i < _t.Ops.Count && i < shown; i++)
                {
                    RegOp o = _t.Ops[i];
                    string val = o.Kind == OpKind.Dword ? o.Dword.ToString() :
                                 o.Kind == OpKind.Delete ? "(deleted)" :
                                 o.Kind == OpKind.Binary ? "(binary)" : "\"" + o.Text + "\"";
                    sb.Append(o.Hive).Append('\\').Append(o.Path).Append("\n  ")
                      .Append(o.Name.Length == 0 ? "(Default)" : o.Name).Append(" = ").Append(val).Append('\n');
                }
                if (_t.Ops.Count > shown) sb.Append("... and " + (_t.Ops.Count - shown) + " more\n");
                TextRenderer.DrawText(g, "REGISTRY", Theme.Tiny, new Point(x, y), Theme.TextFaint);
                y += Theme.D(18);
                TextRenderer.DrawText(g, sb.ToString(), Theme.Mono, new Rectangle(x, y, w, Height - y - Theme.D(10)), Theme.TextDim,
                    TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        private static int Block(Graphics g, string text, Font f, Color c, int x, int y, int w)
        {
            Size s = TextRenderer.MeasureText(g, text, f, new Size(w, Theme.D(1000)), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            TextRenderer.DrawText(g, text, f, new Rectangle(x, y, w, s.Height), c, TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            return y + s.Height;
        }

        private static int Section(Graphics g, string head, string body, Color c, int x, int y, int w)
        {
            TextRenderer.DrawText(g, head, Theme.Tiny, new Point(x, y), Theme.TextFaint);
            return Block(g, body, Theme.Body, c, x, y + Theme.D(18), w) + Theme.D(14);
        }
    }

    // =================================================================== tweaks

    internal sealed class TweaksPage : Page
    {
        private readonly ListBox _cats = new ListBox();
        private readonly SwitchList _list = new SwitchList();
        private readonly DetailPane _detail = new DetailPane();
        private readonly SearchBox _search = new SearchBox("Search tweaks...");
        private readonly List<FlatButton> _filters = new List<FlatButton>();
        private readonly FlatButton _applyHere, _offHere;
        private string _cat = "All";
        private int _filter;            // 0 all, 1 picks, 2 on, 3 off
        private const string New = "New in Vekzy";

        public TweaksPage(MainForm main) : base(main)
        {
            Title = "Tweaks";
            Sub = "Flip anything on or off. Every switch remembers the old value and puts it back when you turn it off.";

            _cats.DrawMode = DrawMode.OwnerDrawFixed;
            _cats.ItemHeight = Theme.D(34);
            _cats.BorderStyle = BorderStyle.None;
            _cats.BackColor = Theme.Bg;
            _cats.ForeColor = Theme.Text;
            _cats.IntegralHeight = false;
            _cats.Items.Add("All");
            _cats.Items.Add(New);
            foreach (string c in VekzyTweaks.Catalog.Categories) _cats.Items.Add(c);
            _cats.DrawItem += DrawCategory;
            _cats.SelectedIndexChanged += delegate
            {
                if (_cats.SelectedItem == null) return;
                _cat = (string)_cats.SelectedItem;
                Fill();
            };
            Controls.Add(_cats);

            Controls.Add(_list);
            Controls.Add(_detail);
            BindTweaks(Main, _list);
            _list.Selected += delegate(Row r) { _detail.Show(r.Tag as Tweak); };
            _list.Empty = "No tweaks match.";

            Controls.Add(_search);
            _search.TextChanged += delegate { Fill(); };

            string[] names = { "Everything", "Picks", "On", "Off" };
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                FlatButton b = Button(names[i], i == 0, delegate { SetFilter(idx); });
                b.Height = Theme.D(30);
                _filters.Add(b);
            }

            _applyHere = Button("Apply picks here", true, delegate { ApplyHere(); });
            _offHere = Button("Turn all off here", false, delegate { OffHere(); });
            _applyHere.Height = _offHere.Height = Theme.D(30);

            Main.StateChanged += delegate
            {
                _cats.Invalidate();
                UpdateSub();
                if (_filter >= 2) Fill(true);
            };

            _cats.SelectedIndex = 0;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkScrollbars(_cats);
        }

        public override bool FocusSearch()
        {
            _search.Focus();
            _search.SelectAll();
            return true;
        }

        public void ShowCategory(string cat)
        {
            int i = _cats.Items.IndexOf(cat);
            if (i >= 0) _cats.SelectedIndex = i;
        }

        private void SetFilter(int f)
        {
            _filter = f;
            for (int i = 0; i < _filters.Count; i++)
            {
                _filters[i].Primary = i == f;
                _filters[i].Invalidate();
            }
            Fill();
        }

        private bool InCategory(Tweak t, string cat)
        {
            if (cat == "All") return true;
            if (cat == New) return CatalogVekzy.Ids.Contains(t.Id);
            return t.Category == cat;
        }

        private List<Tweak> Matching()
        {
            List<Tweak> outList = new List<Tweak>();
            string q = _search.Text.Trim();
            foreach (Tweak t in Main.Catalog)
            {
                if (!InCategory(t, _cat)) continue;
                if (_filter == 1 && !t.Recommended) continue;
                if (_filter == 2 && !Main.IsOn(t)) continue;
                if (_filter == 3 && (Main.IsOn(t) || t.OneShot)) continue;
                if (q.Length > 0 &&
                    t.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.What.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.Why.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                outList.Add(t);
            }
            return outList;
        }

        private void Fill()
        {
            Fill(false);
        }

        private void Fill(bool keepScroll)
        {
            List<Row> rows = new List<Row>();
            foreach (Tweak t in Matching()) rows.Add(RowFor(Main, t));
            _list.SetRows(rows, keepScroll);
            if (!keepScroll) _detail.Show(null);
            UpdateSub();
        }

        private void UpdateSub()
        {
            if (!Main.StatusKnown) { SetSub("Checking what's already on, one sec..."); return; }
            int on = 0, total = 0;
            foreach (Tweak t in Main.Catalog)
            {
                if (!InCategory(t, _cat) || t.OneShot) continue;
                total++;
                if (Main.IsOn(t)) on++;
            }
            SetSub((_cat == "All" ? "All categories" : _cat) + ": " + on + " of " + total + " on.  " +
                   "Click a row for the details, click the switch to flip it.");
        }

        private void ApplyHere()
        {
            List<Tweak> picks = new List<Tweak>();
            foreach (Tweak t in Matching())
                if (t.Recommended && !t.OneShot && !t.Irreversible && !Main.IsOn(t)) picks.Add(t);
            if (picks.Count == 0) { Main.SetStatus("All the picks in this view are already on."); return; }
            if (!Dialog.Ask(this, "Apply picks", "Turn on " + picks.Count + " recommended tweaks in this view?", "Turn them on", "Cancel", false)) return;
            Main.ApplyMany("Applying picks", picks, null);
        }

        private void OffHere()
        {
            List<Tweak> on = new List<Tweak>();
            foreach (Tweak t in Matching())
                if (!t.OneShot && Main.IsOn(t)) on.Add(t);
            if (on.Count == 0) { Main.SetStatus("Nothing in this view is on."); return; }
            if (!Dialog.Ask(this, "Switch off", "Switch off " + on.Count + " tweaks in this view and restore the old values?", "Switch off", "Cancel", false)) return;
            Main.RevertMany("Switching off", on, null);
        }

        private void DrawCategory(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            string cat = (string)_cats.Items[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (SolidBrush bg = new SolidBrush(Theme.Bg)) g.FillRectangle(bg, e.Bounds);
            Rectangle r = new Rectangle(e.Bounds.X, e.Bounds.Y + Theme.D(2), e.Bounds.Width - Theme.D(6), e.Bounds.Height - Theme.D(4));
            if (sel) Theme.FillRounded(g, Theme.CardSelected, r, 8);

            int on = 0, total = 0;
            foreach (Tweak t in Main.Catalog)
            {
                if (!InCategory(t, cat) || t.OneShot) continue;
                total++;
                if (Main.IsOn(t)) on++;
            }
            TextRenderer.DrawText(g, Theme.CategoryGlyph(cat), Theme.IconFontSmall, new Rectangle(r.X + Theme.D(10), r.Y, Theme.D(20), r.Height),
                Theme.Current.ColorfulCategories && cat != "All" ? Theme.CategoryColor(cat) : (sel ? Theme.AccentSoft : Theme.TextFaint),
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, cat, sel ? Theme.BodyBold : Theme.Body, new Rectangle(r.X + Theme.D(36), r.Y, r.Width - Theme.D(96), r.Height),
                sel ? Theme.Text : Theme.TextDim, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            string count = total == 0 ? "" : on + "/" + total;
            TextRenderer.DrawText(g, count, Theme.Small, new Rectangle(r.Right - Theme.D(72), r.Y, Theme.D(62), r.Height),
                on > 0 ? Theme.AccentSoft : Theme.TextFaint, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.Right);
        }

        protected override void DoLayout()
        {
            int y = Top0;
            _search.SetBounds(0, y + Theme.D(3), Theme.D(240), Theme.D(26));
            int x = Theme.D(252);
            foreach (FlatButton b in _filters)
            {
                b.Location = new Point(x, y);
                x += b.Width + Theme.D(6);
            }
            RightAlign(y, _offHere, _applyHere);

            y += Theme.D(44);
            int h = Height - y;
            int dw = Math.Min(Theme.D(360), Math.Max(Theme.D(280), Width / 4));
            _cats.SetBounds(0, y, Theme.D(206), h);
            _list.SetBounds(Theme.D(214), y, Width - Theme.D(214) - dw - Gap, h);
            _detail.SetBounds(Width - dw, y, dw, h);
        }
    }

    // =================================================================== AI tune

    internal sealed class TunePage : Page
    {
        private readonly StatCard _profile = new StatCard(), _cpu = new StatCard(), _gpu = new StatCard(), _ram = new StatCard();
        private readonly SwitchList _plan = new SwitchList();
        private readonly Card _notes = new Card();
        private readonly Label _notesText = new Label();
        private readonly FlatButton _scan, _apply, _lock, _unlock;
        private TunePlan _p;
        private HardwareProfile _hw;

        public TunePage(MainForm main) : base(main)
        {
            Title = "AI Tune";
            Sub = "Reads your hardware, scores it, and picks the tweaks that fit. It doesn't fake overclocks it can't do from Windows.";

            _profile.Heading = "Profile";
            _cpu.Heading = "CPU tier";
            _gpu.Heading = "GPU";
            _ram.Heading = "RAM";
            _notes.Heading = "Things only your BIOS can do";
            foreach (Control c in new Control[] { _profile, _cpu, _gpu, _ram, _plan, _notes }) Controls.Add(c);

            _notesText.ForeColor = Theme.TextDim;
            _notesText.BackColor = Theme.Card;
            _notesText.Font = Theme.Body;
            _notesText.Text = "Scan first.";
            _notes.Controls.Add(_notesText);

            _plan.Empty = "Hit \"Scan my PC\" and the plan shows up here.";

            _scan = Button("Scan my PC", true, delegate { Scan(); });
            _apply = Button("Apply this plan", false, delegate { ApplyPlan(); });
            _lock = Button("Lock NVIDIA clock", false, delegate { Nvidia(true); });
            _unlock = Button("Release clock", false, delegate { Nvidia(false); });
            _apply.Enabled = _lock.Enabled = _unlock.Enabled = false;
        }

        private void Scan()
        {
            _scan.Enabled = false;
            SetSub("Scanning... (WMI can take a few seconds)");
            Main.Read(delegate
            {
                _hw = Hardware.Scan();
                _p = AiTune.Analyse(_hw);
            }, delegate
            {
                _scan.Enabled = true;
                if (_p == null) { SetSub("The scan failed. Check the log."); return; }
                _profile.Set(_p.Profile, "Score " + _p.Score + " / 100", Math.Min(1, _p.Score / 100.0));
                _cpu.Set(_p.CpuTier, _hw.CpuName, -1);
                _gpu.Set(_hw.PrimaryGpu == null ? "none" : (_hw.PrimaryGpu.Vendor == "unknown" ? "GPU" : _hw.PrimaryGpu.Vendor.ToUpperInvariant()), _p.GpuTier, -1);
                _ram.Set(Gb(_hw.TotalRamGb), _p.RamTier + (_hw.Ram.Count > 0 ? "  -  " + _hw.Ram.Count + " stick(s) at " + _hw.Ram[0].ConfiguredSpeed + " MT/s" : ""), -1);

                List<Row> rows = new List<Row>();
                foreach (TuneDecision d in _p.Decisions)
                {
                    Row r = new Row();
                    r.Mode = RowMode.Info;
                    r.Title = d.Lever;
                    r.Subtitle = d.Detail + (d.Note.Length > 0 ? "  -  " + d.Note : "");
                    if (d.Applied) r.Badge("WILL APPLY", Theme.Good); else r.Badge("SKIPPED", Theme.TextDim);
                    rows.Add(r);
                }
                _plan.SetRows(rows);

                StringBuilder sb = new StringBuilder();
                foreach (string s in _p.BiosOnly) sb.Append("- ").Append(s).Append("\n\n");
                if (_p.BiosOnly.Count == 0) sb.Append("Nothing obvious. Your BIOS settings look sensible from here.\n\n");
                foreach (string s in _p.Warnings) sb.Append("! ").Append(s).Append("\n\n");
                _notesText.Text = sb.ToString().Trim();

                _apply.Enabled = true;
                bool nv = _hw.PrimaryGpu != null && _hw.PrimaryGpu.HasNvidiaSmi;
                _lock.Enabled = _unlock.Enabled = nv;
                SetSub("Here's the plan for this machine. Nothing has changed yet.");
            });
        }

        private void ApplyPlan()
        {
            if (_p == null) return;
            if (!Dialog.Ask(this, "AI Tune", "Apply the " + _p.Profile + " plan? A restore point is made first and every change can be undone.", "Apply plan", "Cancel", false)) return;
            Main.EnsureRestorePoint();
            List<string> done = null;
            Main.Run("Applying the AI Tune plan", delegate
            {
                done = AiTune.Execute(_p, Main.Catalog, delegate(string n) { Main.SetStatus("AI Tune: " + n); });
            }, delegate
            {
                Main.MarkReboot();
                Main.ScanAll();
                Main.SetStatus("AI Tune applied " + (done == null ? 0 : done.Count) + " levers. Restart to get all of them.");
            });
        }

        private void Nvidia(bool lockIt)
        {
            string result = "";
            Main.Run(lockIt ? "Locking the GPU clock" : "Releasing the GPU clock", delegate
            {
                result = lockIt ? AiTune.LockNvidiaClocks() : AiTune.UnlockNvidiaClocks();
            }, delegate
            {
                Dialog.Tell(this, "NVIDIA", result + (lockIt ? "\n\nThis lasts until you release it or restart." : ""));
            });
        }

        protected override void DoLayout()
        {
            int y = Top0;
            RightAlign(y, _unlock, _lock, _apply, _scan);
            y += Theme.D(48);
            int cw = (Width - Gap * 3) / 4;
            _profile.SetBounds(0, y, cw, Theme.D(118));
            _cpu.SetBounds(cw + Gap, y, cw, Theme.D(118));
            _gpu.SetBounds((cw + Gap) * 2, y, cw, Theme.D(118));
            _ram.SetBounds((cw + Gap) * 3, y, Width - (cw + Gap) * 3, Theme.D(118));
            y += Theme.D(118) + Gap;
            int nw = Math.Max(Theme.D(300), Width / 3);
            _plan.SetBounds(0, y, Width - nw - Gap, Height - y);
            _notes.SetBounds(Width - nw, y, nw, Height - y);
            _notesText.SetBounds(Theme.D(16), Theme.D(40), nw - Theme.D(32), Height - y - Theme.D(56));
        }
    }

    // =================================================================== memory

    internal sealed class MemoryPage : Page
    {
        private readonly StatCard _used = new StatCard(), _avail = new StatCard(), _installed = new StatCard();
        private readonly SwitchList _list = new SwitchList();
        private readonly FlatButton _standby, _trim, _flush;
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();
        private bool _filled;

        public MemoryPage(MainForm main) : base(main)
        {
            Title = "Memory";
            Sub = "Free RAM is wasted RAM, but a full standby list can still cause hitches in games. These buttons clear it on demand.";
            _used.Heading = "In use";
            _avail.Heading = "Available";
            _installed.Heading = "Installed";
            _used.BarColor = Theme.Gold;
            foreach (Control c in new Control[] { _used, _avail, _installed, _list }) Controls.Add(c);

            _standby = Button("Clear standby cache", true, delegate { Act("Clearing the standby cache", 0); });
            _trim = Button("Trim app working sets", false, delegate { Act("Trimming apps", 1); });
            _flush = Button("Flush modified pages", false, delegate { Act("Flushing modified pages", 2); });

            BindTweaks(Main, _list);
            _timer.Interval = 1500;
            _timer.Tick += delegate { Refresh2(); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) _timer.Stop();
        }

        public override void OnShown()
        {
            _timer.Start();
            Refresh2();
            if (_filled) return;
            _filled = true;
            List<Row> rows = new List<Row>();
            foreach (Tweak t in Main.Catalog)
                if (t.Category == VekzyTweaks.Catalog.CatMemory) rows.Add(RowFor(Main, t));
            _list.SetRows(rows);
        }

        private void Refresh2()
        {
            Memory.Snapshot m = Memory.Read();
            _used.Set(Gb(m.UsedGb), m.LoadPercent + "% of what Windows can use", m.LoadPercent / 100.0);
            _avail.Set(Gb(m.AvailGb), "free plus cached pages Windows can hand out instantly", -1);
            _installed.Set(Gb(m.InstalledGb), "physically installed", -1);
        }

        private void Act(string label, int which)
        {
            double before = Memory.Read().UsedGb, after = 0;
            Main.Run(label, delegate
            {
                if (which == 0) Memory.PurgeStandbyList();
                else if (which == 1) Memory.TrimProcesses(null);
                else Memory.FlushModifiedList();
                after = Memory.Read().UsedGb;
            }, delegate
            {
                Main.SetStatus(label + ": " + before + " GB -> " + after + " GB in use.");
                Refresh2();
            });
        }

        protected override void DoLayout()
        {
            int y = Top0;
            RightAlign(y, _flush, _trim, _standby);
            y += Theme.D(48);
            int cw = (Width - Gap * 2) / 3;
            _used.SetBounds(0, y, cw, Theme.D(118));
            _avail.SetBounds(cw + Gap, y, cw, Theme.D(118));
            _installed.SetBounds((cw + Gap) * 2, y, Width - (cw + Gap) * 2, Theme.D(118));
            y += Theme.D(118) + Gap;
            _list.SetBounds(0, y, Width, Height - y);
        }
    }

    // =================================================================== startup

    internal sealed class StartupPage : Page
    {
        private readonly SwitchList _list = new SwitchList();
        private readonly FlatButton _refresh, _allOff, _allOn;
        private List<StartupEntry> _entries = new List<StartupEntry>();

        public StartupPage(MainForm main) : base(main)
        {
            Title = "Startup apps";
            Sub = "Everything that starts with Windows. Switching one off parks it, nothing is deleted, flip it back any time.";
            Controls.Add(_list);
            _list.Empty = "Loading...";

            _refresh = Button("Refresh", false, delegate { Reload(); });
            _allOff = Button("Turn off all non-Microsoft", true, delegate { AllOff(); });
            _allOn = Button("Turn everything back on", false, delegate { AllOn(); });

            _list.Toggled += delegate(Row r)
            {
                StartupEntry e = (StartupEntry)r.Tag;
                bool want = !r.On;
                bool ok = false;
                r.Busy = true;
                _list.Invalidate();
                Main.Run((want ? "Enabling " : "Disabling ") + e.Name, delegate
                {
                    ok = want ? Startup.Enable(e) : Startup.Disable(e);
                }, delegate
                {
                    r.Busy = false;
                    r.On = e.Enabled;
                    _list.Invalidate();
                    if (!ok) Toast.Warn(Main, "Couldn't change " + e.Name, "It may be protected. The log has the details.");
                    else if (e.Enabled) Toast.Info(Main, e.Name, "Will start with Windows again.");
                    else Toast.Good(Main, e.Name, "Won't start with Windows anymore.");
                });
            };
        }

        public override void OnShown()
        {
            Reload();
        }

        private void Reload()
        {
            List<StartupEntry> found = null;
            Main.Read(delegate { found = Startup.Scan(); }, delegate
            {
                _entries = found ?? new List<StartupEntry>();
                List<Row> rows = new List<Row>();
                int on = 0;
                foreach (StartupEntry e in _entries)
                {
                    Row r = new Row();
                    r.Title = e.Name;
                    r.Subtitle = e.Command;
                    r.On = e.Enabled;
                    r.Tag = e;
                    r.Badge(e.Kind == StartupKind.RunKey ? "REGISTRY" : e.Kind == StartupKind.Folder ? "FOLDER" : "TASK", Theme.TextDim);
                    if (e.Microsoft) r.Badge("MICROSOFT", Theme.Gold);
                    else if (Startup.IsEssential(e)) r.Badge("KEEP", Theme.Good);
                    if (e.Enabled) on++;
                    rows.Add(r);
                }
                _list.Empty = "Nothing starts with Windows. Clean.";
                _list.SetRows(rows);
                SetSub(on + " of " + _entries.Count + " start with Windows. Switching one off parks it, nothing is deleted.");
            });
        }

        private void AllOff()
        {
            if (!Dialog.Ask(this, "Startup apps",
                    "Stop every non-Microsoft app from starting with Windows?\n\n" +
                    "Driver helpers (audio, graphics, touchpad, keyboard) and antivirus are kept, those are marked KEEP. You can turn any of the others back on here later.",
                    "Turn them off", "Cancel", false)) return;
            List<StartupEntry> list = _entries;
            int n = 0;
            Main.Run("Disabling startup apps", delegate { n = Startup.DisableAllThirdParty(list, null); }, delegate
            {
                Main.SetStatus(n + " startup apps switched off.");
                Reload();
            });
        }

        private void AllOn()
        {
            List<StartupEntry> list = _entries;
            int n = 0;
            Main.Run("Re-enabling startup apps", delegate { n = Startup.EnableAll(list); }, delegate
            {
                Main.SetStatus(n + " startup apps switched back on.");
                Reload();
            });
        }

        protected override void DoLayout()
        {
            RightAlign(Top0, _refresh, _allOn, _allOff);
            _list.SetBounds(0, Top0 + Theme.D(48), Width, Height - Top0 - Theme.D(48));
        }
    }

    // =================================================================== storage

    internal sealed class StoragePage : Page
    {
        private readonly StatCard _free = new StatCard(), _reclaim = new StatCard();
        private readonly SwitchList _list = new SwitchList();
        private readonly FlatButton _quick, _deep, _refresh;

        public StoragePage(MainForm main) : base(main)
        {
            Title = "Storage";
            Sub = "What's taking space on the system drive, and clean-up jobs to get it back.";
            _free.Heading = "Free space";
            _reclaim.Heading = "Could be reclaimed";
            _reclaim.BarColor = Theme.Good;
            foreach (Control c in new Control[] { _free, _reclaim, _list }) Controls.Add(c);
            _list.Empty = "Measuring...";

            _quick = Button("Quick clean (safe)", true, delegate { Clean(false); });
            _deep = Button("Deep clean", false, delegate { Clean(true); });
            _refresh = Button("Measure again", false, delegate { Reload(); });

            BindTweaks(Main, _list);
        }

        public override void OnShown()
        {
            if (_list.Rows.Count == 0) Reload();
        }

        private void Reload()
        {
            SpaceReport rep = null;
            _list.SetRows(null);
            _list.Empty = "Measuring folders, this can take a moment on a big drive...";
            Main.Read(delegate { rep = Storage.Report(); }, delegate
            {
                if (rep == null) return;
                _free.Set(Gb(rep.FreeGb), "free of " + Gb(rep.TotalGb) + " on " + rep.Drive, rep.TotalGb > 0 ? 1 - rep.FreeGb / rep.TotalGb : 0);
                _reclaim.Set(Gb(rep.ReclaimableGb), "in caches, temp files and leftovers", rep.TotalGb > 0 ? rep.ReclaimableGb / rep.TotalGb * 10 : 0);

                List<Row> rows = new List<Row>();
                foreach (SpaceEntry e in rep.Entries)
                {
                    if (!e.Exists) continue;
                    Row r = new Row();
                    r.Mode = RowMode.Info;
                    r.Title = e.Name;
                    r.Subtitle = e.Note.Length > 0 ? e.Note : e.Path;
                    r.Right = SizeText(e.Bytes);
                    if (e.Reclaimable) r.Badge(e.Safe ? "SAFE TO CLEAN" : "CLEANABLE", e.Safe ? Theme.Good : Theme.Gold);
                    rows.Add(r);
                }
                foreach (Tweak t in Main.Catalog)
                    if (t.Category == VekzyTweaks.Catalog.CatDebloat || (t.Category == VekzyTweaks.Catalog.CatStorage && t.OneShot))
                        rows.Add(RowFor(Main, t));
                _list.SetRows(rows);
            });
        }

        private void Clean(bool deep)
        {
            if (deep && !Dialog.Ask(this, "Deep clean",
                    "Deep clean also compacts the Windows component store and removes old update backups.\n\n" +
                    "You won't be able to uninstall updates that are already installed. That part is permanent.",
                    "Deep clean", "Cancel", true)) return;

            Storage.ReclaimResult r = null;
            Main.Run(deep ? "Deep clean" : "Quick clean", delegate
            {
                r = deep ? Storage.ReclaimDeep(delegate(string s) { Main.SetStatus("Cleaning: " + s); })
                         : Storage.ReclaimSafe(delegate(string s) { Main.SetStatus("Cleaning: " + s); });
            }, delegate
            {
                if (r != null)
                    Dialog.Tell(this, "Freed " + r.FreedGb + " GB", string.Join("\n", r.Steps.ToArray()));
                Reload();
            });
        }

        protected override void DoLayout()
        {
            RightAlign(Top0, _refresh, _deep, _quick);
            int y = Top0 + Theme.D(48);
            int cw = (Width - Gap) / 2;
            _free.SetBounds(0, y, cw, Theme.D(112));
            _reclaim.SetBounds(cw + Gap, y, Width - cw - Gap, Theme.D(112));
            y += Theme.D(112) + Gap;
            _list.SetBounds(0, y, Width, Height - y);
        }
    }

    // =================================================================== processes

    internal sealed class ProcessesPage : Page
    {
        private readonly StatCard _count = new StatCard(), _mem = new StatCard(), _threads = new StatCard(), _handles = new StatCard();
        private readonly SwitchList _list = new SwitchList();
        private readonly FlatButton _refresh, _lean;

        public ProcessesPage(MainForm main) : base(main)
        {
            Title = "Processes";
            Sub = "What's actually running, grouped by name, biggest first.";
            _count.Heading = "Processes";
            _mem.Heading = "Memory they hold";
            _threads.Heading = "Threads";
            _handles.Heading = "Handles";
            foreach (Control c in new Control[] { _count, _mem, _threads, _handles, _list }) Controls.Add(c);
            _list.Empty = "Counting...";

            _refresh = Button("Refresh", false, delegate { Reload(); });
            _lean = Button("Lean mode", true, delegate { Lean(); });

            _list.Clicked += delegate(Row r)
            {
                ProcGroup g = (ProcGroup)r.Tag;
                if (!Dialog.Ask(this, "End " + g.Name + "?", "End every \"" + g.Name + "\" process (" + g.Count + ")? Unsaved work in it is lost.", "End it", "Cancel", true)) return;
                string err = "";
                int n = Census.End(g.Name, out err);
                Main.SetStatus(n > 0 ? "Ended " + n + " " + g.Name + " process(es)." : "Couldn't end " + g.Name + ": " + err);
                Reload();
            };
        }

        public override void OnShown()
        {
            Reload();
        }

        private void Reload()
        {
            CensusSnapshot s = null;
            Main.Read(delegate { s = Census.Take(); }, delegate
            {
                if (s == null) return;
                _count.Set(s.ProcessCount.ToString(), s.Groups.Count + " different programs", -1);
                _mem.Set(Gb(s.WorkingSetGb), Gb(s.PrivateGb) + " private", -1);
                _threads.Set(s.Threads.ToString("N0"), "", -1);
                _handles.Set(s.Handles.ToString("N0"), "", -1);

                List<Row> rows = new List<Row>();
                foreach (ProcGroup g in s.Top(60))
                {
                    Row r = new Row();
                    r.Title = g.Name + (g.Count > 1 ? "  x" + g.Count : "");
                    r.Subtitle = g.Path.Length > 0 ? g.Path : "(protected or system process)";
                    r.Right = g.WorkingSetMb >= 1024 ? Math.Round(g.WorkingSetMb / 1024, 2) + " GB" : Math.Round(g.WorkingSetMb) + " MB";
                    r.Tag = g;
                    // No path means we couldn't even open it: protected or kernel-side.
                    // Offering an End button that can only fail is just noise.
                    bool self = string.Equals(g.Name, Process.GetCurrentProcess().ProcessName, StringComparison.OrdinalIgnoreCase);
                    if (self) { r.Mode = RowMode.Info; r.Badge("THIS APP", Theme.AccentSoft); }
                    else if (g.Microsoft || g.Path.Length == 0) { r.Mode = RowMode.Info; r.Badge(g.Microsoft ? "WINDOWS" : "PROTECTED", Theme.TextDim); }
                    else { r.Mode = RowMode.Button; r.ButtonText = "End"; }
                    rows.Add(r);
                }
                _list.SetRows(rows);
            });
        }

        private void Lean()
        {
            if (!Dialog.Ask(this, "Lean mode",
                    "Lean mode turns on the memory and background-app tweaks, parks non-Microsoft startup apps and trims everything that's running.\n\nAll of it can be undone.",
                    "Go lean", "Cancel", false)) return;
            Main.EnsureRestorePoint();
            LeanResult r = null;
            Main.Run("Lean mode", delegate
            {
                r = LeanMode.Run(Main.Catalog, false, delegate(string s) { Main.SetStatus("Lean mode: " + s); });
            }, delegate
            {
                if (r == null) return;
                if (r.RebootNeeded) Main.MarkReboot();
                Main.ScanAll();
                Dialog.Tell(this, "Lean mode done",
                    "RAM in use: " + r.UsedBeforeGb + " GB -> " + r.UsedAfterGb + " GB\n" +
                    "Processes: " + r.ProcBefore + " -> " + r.ProcAfter + "\n" +
                    "Startup apps parked: " + r.StartupDisabled + "\n" +
                    "Tweaks applied: " + r.TweaksApplied + (r.TweaksFailed > 0 ? " (" + r.TweaksFailed + " failed)" : ""));
                Reload();
            });
        }

        protected override void DoLayout()
        {
            RightAlign(Top0, _refresh, _lean);
            int y = Top0 + Theme.D(48);
            int cw = (Width - Gap * 3) / 4;
            _count.SetBounds(0, y, cw, Theme.D(104));
            _mem.SetBounds(cw + Gap, y, cw, Theme.D(104));
            _threads.SetBounds((cw + Gap) * 2, y, cw, Theme.D(104));
            _handles.SetBounds((cw + Gap) * 3, y, Width - (cw + Gap) * 3, Theme.D(104));
            y += Theme.D(104) + Gap;
            _list.SetBounds(0, y, Width, Height - y);
        }
    }

    // =================================================================== boot

    internal sealed class BootPage : Page
    {
        private readonly StatCard _last = new StatCard(), _avg = new StatCard(), _best = new StatCard(), _uptime = new StatCard();
        private readonly SwitchList _list = new SwitchList();
        private readonly FlatButton _enable, _refresh, _tweaks;

        public BootPage(MainForm main) : base(main)
        {
            Title = "Boot time";
            Sub = "Windows times every boot itself. These are its numbers, not a guess.";
            _last.Heading = "Last boot";
            _avg.Heading = "Average";
            _best.Heading = "Best / worst";
            _uptime.Heading = "Up for";
            foreach (Control c in new Control[] { _last, _avg, _best, _uptime, _list }) Controls.Add(c);
            _list.Empty = "Reading the boot log...";

            _enable = Button("Turn on boot history", false, delegate
            {
                string msg;
                BootTime.EnableLog(out msg);
                Main.SetStatus(msg);
                Reload();
            });
            _refresh = Button("Refresh", false, delegate { Reload(); });
            _tweaks = Button("Boot tweaks", true, delegate
            {
                TweaksPage tp = Main.ShowPage<TweaksPage>();
                if (tp != null) tp.ShowCategory(VekzyTweaks.Catalog.CatBoot);
            });
        }

        public override void OnShown()
        {
            Reload();
        }

        private void Reload()
        {
            BootReport b = null;
            Main.Read(delegate { b = BootTime.Read(); }, delegate
            {
                if (b == null) return;
                _enable.Visible = !b.LogEnabled;
                _last.Set(b.LastSeconds > 0 ? Math.Round(b.LastSeconds, 1) + " s" : "-", b.Verdict, b.LastSeconds > 0 ? Math.Min(1, b.LastSeconds / 60) : -1);
                _avg.Set(b.AverageSeconds > 0 ? b.AverageSeconds + " s" : "-", "over " + b.Samples.Count + " boots", -1);
                _best.Set(b.BestSeconds > 0 ? Math.Round(b.BestSeconds, 1) + " s" : "-", "worst " + Math.Round(b.WorstSeconds, 1) + " s", -1);
                _uptime.Set(b.Uptime.Days > 0 ? b.Uptime.Days + "d " + b.Uptime.Hours + "h" : b.Uptime.Hours + "h " + b.Uptime.Minutes + "m",
                    (b.FastStartup ? "Fast Startup is on, so shutdown doesn't fully reset" : "Fast Startup is off"), -1);

                List<Row> rows = new List<Row>();
                foreach (SlowItem s in b.Slow)
                {
                    Row r = new Row();
                    r.Mode = RowMode.Info;
                    r.Title = s.Name;
                    r.Subtitle = s.Detail;
                    r.Right = Math.Round(s.Seconds, 1) + " s";
                    r.Badge("SLOWED BOOT", Theme.Gold);
                    rows.Add(r);
                }
                _list.Empty = b.Error.Length > 0 ? b.Error : "Windows didn't flag anything as slowing down boot.";
                _list.SetRows(rows);
            });
        }

        protected override void DoLayout()
        {
            RightAlign(Top0, _enable, _refresh, _tweaks);
            int y = Top0 + Theme.D(48);
            int cw = (Width - Gap * 3) / 4;
            _last.SetBounds(0, y, cw, Theme.D(112));
            _avg.SetBounds(cw + Gap, y, cw, Theme.D(112));
            _best.SetBounds((cw + Gap) * 2, y, cw, Theme.D(112));
            _uptime.SetBounds((cw + Gap) * 3, y, Width - (cw + Gap) * 3, Theme.D(112));
            y += Theme.D(112) + Gap;
            _list.SetBounds(0, y, Width, Height - y);
        }
    }

    // =================================================================== safety

    internal sealed class SafetyPage : Page
    {
        private readonly Card _restore = new Card(), _undo = new Card(), _files = new Card(), _system = new Card(), _options = new Card();
        private readonly CheckBox _intro = new CheckBox(), _auto = new CheckBox();
        private readonly FlatButton _looks = new FlatButton("Colours and look...", false);

        public SafetyPage(MainForm main) : base(main)
        {
            Title = "Backup & revert";
            Sub = "Every switch stores the original value before it writes anything. This page is the big red undo button.";

            _restore.Heading = "Restore point";
            _undo.Heading = "Undo";
            _files.Heading = "Your data";
            _system.Heading = "Windows";
            _options.Heading = "Options";
            foreach (Card c in new Card[] { _restore, _undo, _files, _system, _options }) Controls.Add(c);

            AddText(_restore, "A System Restore checkpoint is made automatically before your first change. You can also make one any time.");
            AddButtons(_restore,
                Btn("Make one now", true, delegate { DashboardPage.MakeRestorePoint(Main); }),
                Btn("Open System Restore", false, delegate { Launch("rstrui.exe", ""); }));

            AddText(_undo, "Puts every setting back exactly how it was before VekzyTweaks touched it. Deleted files (clean-ups) can't come back.");
            FlatButton undo = Btn("Undo everything", false, delegate { DashboardPage.UndoEverything(Main); });
            undo.Danger = true;
            AddButtons(_undo, undo, Btn("Re-check what's on", false, delegate { Main.ScanAll(); }));

            AddText(_files, "Logs, the saved original values (state.db) and a registry export all live in " + Logger.Dir + ".");
            AddButtons(_files, Btn("Open folder", false, delegate { Launch("explorer.exe", "\"" + Logger.Dir + "\""); }));

            AddText(_system, "Some changes (Explorer, the context menu) show up after Explorer restarts. Others need a full restart.");
            AddButtons(_system,
                Btn("Restart Explorer", false, delegate { Main.RestartExplorer(); }),
                Btn("Restart PC", false, delegate { Main.AskReboot(); }));

            Style(_intro, "Play the intro when VekzyTweaks starts", State.GetBool("ui.intro", true));
            Style(_auto, "Make a restore point before the first change", State.GetBool("ui.autorestore", true));
            _intro.CheckedChanged += delegate { State.SetBool("ui.intro", _intro.Checked); State.Save(); };
            _auto.CheckedChanged += delegate { State.SetBool("ui.autorestore", _auto.Checked); State.Save(); };
            _options.Controls.Add(_intro);
            _options.Controls.Add(_auto);

            // appearance lives on its own page now; this is just a shortcut to it
            _looks.Height = Theme.D(30);
            _looks.Click += delegate { Main.ShowPage<AppearancePage>(); };
            _options.Controls.Add(_looks);
        }

        private FlatButton Btn(string text, bool primary, EventHandler click)
        {
            FlatButton b = new FlatButton(text, primary);
            b.Click += click;
            return b;
        }

        private static void AddText(Card c, string text)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = Theme.TextDim;
            l.BackColor = Theme.Card;
            l.Font = Theme.Body;
            l.Location = new Point(Theme.D(16), Theme.D(40));
            l.Size = new Size(Theme.D(300), Theme.D(44));
            l.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            c.Controls.Add(l);
        }

        private static void AddButtons(Card c, params FlatButton[] buttons)
        {
            int x = Theme.D(16);
            foreach (FlatButton b in buttons)
            {
                b.Location = new Point(x, Theme.D(92));
                x += b.Width + Theme.D(8);
                c.Controls.Add(b);
            }
        }

        private static void Style(CheckBox cb, string text, bool on)
        {
            cb.Text = text;
            cb.Checked = on;
            cb.ForeColor = Theme.Text;
            cb.BackColor = Theme.Card;
            cb.Font = Theme.Body;
            cb.FlatStyle = FlatStyle.Flat;
            cb.FlatAppearance.BorderColor = Theme.Line;
            cb.FlatAppearance.CheckedBackColor = Theme.Accent;
            cb.AutoSize = true;
        }

        private static void Launch(string exe, string args)
        {
            try { Process.Start(exe, args); } catch { }
        }

        protected override void DoLayout()
        {
            int y = Top0;
            int cw = (Width - Gap) / 2;
            Card[] cards = { _restore, _undo, _files, _system };
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].SetBounds((i % 2) * (cw + Gap), y + (i / 2) * (Theme.D(150) + Gap), i % 2 == 0 ? cw : Width - cw - Gap, Theme.D(150));
                foreach (Control c in cards[i].Controls)
                    if (c is Label) c.Width = cards[i].Width - Theme.D(32);
            }
            y += (Theme.D(150) + Gap) * 2;
            _options.SetBounds(0, y, Width, Theme.D(110));
            _intro.Location = new Point(Theme.D(16), Theme.D(42));
            _auto.Location = new Point(Theme.D(16), Theme.D(70));
            _looks.Location = new Point(_options.Width - _looks.Width - Theme.D(16), Theme.D(44));
        }
    }

    /// <summary>A round colour button for the accent picker.</summary>
    internal sealed class Swatch : Control
    {
        private Color _c;
        private bool _hover;
        public bool Selected;

        public bool Plus;      // the "pick your own colour" swatch

        public Color Color
        {
            get { return _c; }
            set { _c = value; Invalidate(); }
        }

        public Swatch(Color c, string name)
        {
            _c = c;
            Size = new Size(Theme.D(30), Theme.D(30));
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            new ToolTip().SetToolTip(this, name);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Theme.Card);
            int pad = Theme.D(5);
            Rectangle dot = new Rectangle(pad, pad, Width - pad * 2 - 1, Height - pad * 2 - 1);
            if (Plus)
            {
                // a little colour wheel, so it reads as "any colour"
                Color[] wheel = { Color.Red, Color.Yellow, Color.Lime, Color.Cyan, Color.Blue, Color.Magenta };
                for (int i = 0; i < wheel.Length; i++)
                    using (SolidBrush b = new SolidBrush(wheel[i]))
                        g.FillPie(b, dot, i * 60 - 90, 60);
                using (SolidBrush c = new SolidBrush(_c))
                    g.FillEllipse(c, dot.X + dot.Width / 4, dot.Y + dot.Height / 4, dot.Width / 2, dot.Height / 2);
            }
            else
                using (SolidBrush b = new SolidBrush(_c))
                    g.FillEllipse(b, dot);
            if (Selected || _hover)
                using (Pen p = new Pen(Selected ? Theme.Text : Theme.TextFaint, 2f * Theme.Scale))
                    g.DrawEllipse(p, Theme.D(1), Theme.D(1), Width - Theme.D(3), Height - Theme.D(3));
        }
    }
}
