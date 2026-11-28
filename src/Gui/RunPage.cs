using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// Which tweaks each one-click preset runs. Shared by the Run page and the
    /// dashboard so "Full send" means the same thing everywhere.
    ///
    /// None of the presets ever run clean-ups that delete files, and only
    /// "Everything" can include security-off tweaks, and only if you tick the box.
    /// </summary>
    internal static class Presets
    {
        private static readonly string[] GamerCats =
        {
            VekzyTweaks.Catalog.CatGaming, VekzyTweaks.Catalog.CatLatency,
            VekzyTweaks.Catalog.CatNetwork, VekzyTweaks.Catalog.CatPower
        };

        /// <summary>Things no bulk run should ever touch on its own.</summary>
        public static bool BulkSafe(Tweak t)
        {
            return !t.OneShot && !t.Irreversible && t.Category != VekzyTweaks.Catalog.CatDebloat;
        }

        public static List<Tweak> Safe(List<Tweak> all)
        {
            List<Tweak> l = new List<Tweak>();
            foreach (Tweak t in all)
                if (BulkSafe(t) && !t.LowersSecurity && t.Risk == Risk.Safe) l.Add(t);
            return l;
        }

        public static List<Tweak> Picks(List<Tweak> all)
        {
            List<Tweak> l = new List<Tweak>();
            foreach (Tweak t in all)
                if (BulkSafe(t) && !t.LowersSecurity && t.Recommended) l.Add(t);
            return l;
        }

        public static List<Tweak> Gamer(List<Tweak> all)
        {
            List<Tweak> l = new List<Tweak>();
            foreach (Tweak t in all)
            {
                if (!BulkSafe(t) || t.LowersSecurity) continue;
                bool gamerCat = Array.IndexOf(GamerCats, t.Category) >= 0 && t.Risk != Risk.Aggressive;
                if (t.Recommended || gamerCat) l.Add(t);
            }
            return l;
        }

        public static List<Tweak> Everything(List<Tweak> all, bool includeSecurity)
        {
            List<Tweak> l = new List<Tweak>();
            foreach (Tweak t in all)
                if (BulkSafe(t) && (includeSecurity || !t.LowersSecurity)) l.Add(t);
            return l;
        }

        public static int Pending(MainForm main, List<Tweak> list)
        {
            int n = 0;
            foreach (Tweak t in list) if (!main.IsOn(t)) n++;
            return n;
        }
    }

    /// <summary>One preset: a title, what it does, how much is left to do, and a Run button.</summary>
    internal sealed class PresetCard : Card
    {
        public string Desc = "";
        public string Count = "";
        public Color Tint = Theme.Accent;
        public readonly FlatButton Go;

        public PresetCard(string heading, string desc, string button, bool primary)
        {
            Heading = heading;
            Desc = desc;
            Go = new FlatButton(button, primary);
            Controls.Add(Go);
            Resize += delegate { Go.SetBounds(Theme.D(16), Height - Go.Height - Theme.D(14), Width - Theme.D(32), Go.Height); };
        }

        protected override void PaintBody(Graphics g)
        {
            int s16 = Theme.D(16);
            // a coloured wash in the top-right corner, so each preset has its own feel
            if (Theme.Current.Glow)
                Theme.Glow(g, new RectangleF(Width * 0.45f, -Height * 0.55f, Width * 0.9f, Height * 1.1f), Tint, 34);
            using (SolidBrush b = new SolidBrush(Tint))
                g.FillRectangle(b, s16, Theme.D(36), Theme.D(26), Theme.D(2));
            Rectangle desc = new Rectangle(s16, Theme.D(44), Width - s16 * 2, Height - Theme.D(44) - Go.Height - Theme.D(44));
            TextRenderer.DrawText(g, Desc, Theme.Small, desc, Theme.TextDim,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Count, Theme.BodyBold, new Rectangle(s16, Go.Top - Theme.D(28), Width - s16 * 2, Theme.D(22)),
                Theme.Text, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>
    /// Run tweaks: one-click presets on top, and below them a list where you tick
    /// exactly what you want and run (or undo) just that.
    /// </summary>
    internal sealed class RunPage : Page
    {
        private readonly PresetCard _safe, _picks, _gamer, _all;
        private readonly SwitchList _list = new SwitchList();
        private readonly SearchBox _search = new SearchBox("Search to narrow the list...");
        private readonly FlatButton _tickPicks, _tickSafe, _tickNone, _tickAll, _save, _load, _copyCode, _pasteCode, _undo, _run;
        private readonly HashSet<string> _ticked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _filled;

        public RunPage(MainForm main) : base(main)
        {
            Title = "Run tweaks";
            Sub = "Run a whole preset in one click, or tick exactly the tweaks you want and run just those.";

            _safe = new PresetCard("Safe only", "Every tweak with no downside at all. Nothing stops working.", "Run safe tweaks", false);
            _safe.Tint = Theme.Good;
            _safe.Glyph = "\uEA18";
            _safe.GlyphColor = Theme.Good;
            _picks = new PresetCard("Recommended", "The picks: the best speed-up for the least trade-off. Same as Full send on the dashboard.", "Run recommended", true);
            _gamer = new PresetCard("Gamer max", "Recommended, plus every non-aggressive gaming, latency, network and power tweak.", "Run gamer max", false);
            _gamer.Tint = Theme.Gold;
            _gamer.Glyph = "\uE7FC";
            _gamer.GlyphColor = Theme.Gold;
            _picks.Glyph = "\uE735";
            _picks.GlyphColor = Theme.Accent;
            _all = new PresetCard("Everything", "Every tweak that can be switched back off. Security-off tweaks only if you ask. Clean-ups never.", "Run everything", false);
            _all.Tint = Theme.Bad;
            _all.Glyph = "\uE945";
            _all.GlyphColor = Theme.Bad;
            foreach (PresetCard c in new PresetCard[] { _safe, _picks, _gamer, _all }) Controls.Add(c);

            _safe.Go.Click += delegate { RunPreset("Safe only", Presets.Safe(Main.Catalog)); };
            _picks.Go.Click += delegate { RunPreset("Recommended", Presets.Picks(Main.Catalog)); };
            _gamer.Go.Click += delegate { RunPreset("Gamer max", Presets.Gamer(Main.Catalog)); };
            _all.Go.Click += delegate { RunEverything(); };

            Controls.Add(_search);
            _search.TextChanged += delegate { Fill(false); };

            _tickPicks = Small("Tick picks", delegate { TickWhere(delegate(Tweak t) { return Presets.BulkSafe(t) && !t.LowersSecurity && t.Recommended; }); });
            _tickSafe = Small("Tick safe", delegate { TickWhere(delegate(Tweak t) { return Presets.BulkSafe(t) && !t.LowersSecurity && t.Risk == Risk.Safe; }); });
            // Same filter as "Run everything": no one-off clean-ups and no debloat jobs.
            // Tick all used to include those, which is how "tick all, run" ended up
            // deleting driver packages.
            _tickAll = Small("Tick all", delegate { TickWhere(delegate(Tweak t) { return Presets.BulkSafe(t) && !t.LowersSecurity; }); });
            _tickNone = Small("Clear", delegate { _ticked.Clear(); Fill(true); Persist(); });
            _save = Small("Save list...", delegate { SaveSelection(); });
            _load = Small("Load list...", delegate { LoadSelection(); });
            _copyCode = Small("Copy share code", delegate { CopyCode(); });
            _pasteCode = Small("Paste share code", delegate { PasteCode(); });
            _undo = Button("Undo ticked", false, delegate { UndoTicked(); });
            _run = Button("Run ticked (0)", true, delegate { RunTicked(); });
            _undo.Height = _run.Height = Theme.D(30);

            Controls.Add(_list);
            _list.Empty = "No tweaks match that search.";
            _list.Ticked += delegate(Row r)
            {
                Tweak t = (Tweak)r.Tag;
                if (r.On) _ticked.Add(t.Id); else _ticked.Remove(t.Id);
                Persist();
                UpdateRunButton();
            };

            foreach (string id in State.Get("ui.ticked", "").Split(','))
                if (id.Trim().Length > 0) _ticked.Add(id.Trim());

            Main.StateChanged += delegate
            {
                UpdateCounts();
                if (_filled) Fill(true);
            };
        }

        public override bool FocusSearch()
        {
            _search.Focus();
            _search.SelectAll();
            return true;
        }

        private FlatButton Small(string text, EventHandler click)
        {
            FlatButton b = Button(text, false, click);
            b.Height = Theme.D(30);
            return b;
        }

        public override void OnShown()
        {
            UpdateCounts();
            if (_filled) return;
            _filled = true;
            Fill(false);
        }

        // ---------------------------------------------------------------- presets

        private void UpdateCounts()
        {
            if (!Main.StatusKnown)
            {
                foreach (PresetCard c in new PresetCard[] { _safe, _picks, _gamer, _all }) { c.Count = "Checking..."; c.Invalidate(); }
                return;
            }
            SetCount(_safe, Presets.Safe(Main.Catalog));
            SetCount(_picks, Presets.Picks(Main.Catalog));
            SetCount(_gamer, Presets.Gamer(Main.Catalog));
            SetCount(_all, Presets.Everything(Main.Catalog, false));
        }

        private void SetCount(PresetCard c, List<Tweak> list)
        {
            int todo = Presets.Pending(Main, list);
            c.Count = todo == 0 ? "All " + list.Count + " already on" : todo + " to turn on  -  " + (list.Count - todo) + " already on";
            c.Go.Enabled = todo > 0;
            c.Invalidate();
        }

        private void RunPreset(string name, List<Tweak> list)
        {
            List<Tweak> todo = new List<Tweak>();
            foreach (Tweak t in list) if (!Main.IsOn(t)) todo.Add(t);
            if (todo.Count == 0) { Dialog.Tell(this, name, "Everything in this preset is already on."); return; }

            int risky = 0;
            foreach (Tweak t in todo) if (t.Risk != Risk.Safe) risky++;
            string body = "This turns on " + todo.Count + " tweaks" +
                          (risky > 0 ? ", " + risky + " of them with a small trade-off (it's listed on each tweak)" : "") + ".\n\n" +
                          "A restore point is made first, and each one can be switched back off on its own or all at once from Backup & revert.";
            if (Dialog.Ask(this, name, body, "Run " + todo.Count + " tweaks", "Cancel", false))
                Main.RunBatch(name, todo, false, null);
        }

        private void RunEverything()
        {
            bool security = false;
            List<Tweak> baseline = Presets.Everything(Main.Catalog, false);
            int todo = Presets.Pending(Main, baseline);
            int aggressive = 0;
            foreach (Tweak t in baseline) if (!Main.IsOn(t) && t.Risk == Risk.Aggressive) aggressive++;

            string body = "This turns on every tweak that can be switched back off: " + todo + " of them, " + aggressive + " marked aggressive.\n\n" +
                          "Some features will stop working (Xbox services, printing, search indexing and more). Every tweak's page says exactly what.\n\n" +
                          "Clean-ups that delete files are never part of this.";
            if (!Dialog.Ask(this, "Run everything", body, "Run everything", "Cancel", true,
                    "Also switch off security (Defender, firewall, UAC, SmartScreen, Windows Update). Not recommended.", ref security))
                return;

            if (security && !Dialog.Ask(this, "Are you sure?",
                    "With these off, your PC has no antivirus, no firewall and no security updates. Only do this on an offline or throwaway machine.",
                    "Yes, I understand", "Leave security on", true))
                security = false;

            List<Tweak> list = new List<Tweak>();
            foreach (Tweak t in Presets.Everything(Main.Catalog, security)) if (!Main.IsOn(t)) list.Add(t);
            Main.RunBatch("Run everything", list, false, null);
        }

        // ---------------------------------------------------------------- picking

        private void TickWhere(Predicate<Tweak> pred)
        {
            foreach (Tweak t in Main.Catalog) if (pred(t)) _ticked.Add(t.Id);
            Persist();
            Fill(true);
        }

        private void Persist()
        {
            State.Set("ui.ticked", string.Join(",", new List<string>(_ticked).ToArray()));
            State.Save();
        }

        private List<Tweak> Ticked()
        {
            List<Tweak> l = new List<Tweak>();
            foreach (Tweak t in Main.Catalog) if (_ticked.Contains(t.Id)) l.Add(t);
            return l;
        }

        private void UpdateRunButton()
        {
            int n = _ticked.Count;
            _run.SetText("Run ticked (" + n + ")");
            _run.Enabled = n > 0;
            _undo.Enabled = n > 0;
            DoLayout();
        }

        private void Fill(bool keepScroll)
        {
            string q = _search.Text.Trim();
            List<Row> rows = new List<Row>();
            foreach (Tweak t in Main.Catalog)
            {
                if (q.Length > 0 &&
                    t.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.What.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.Category.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                Row r = RowFor(Main, t);
                r.Mode = RowMode.Check;
                r.On = _ticked.Contains(t.Id);
                r.Disabled = false;
                r.Subtitle = t.Category + "  -  " + t.What;
                r.Right = t.OneShot ? "runs once" : (!Main.StatusKnown ? "" : Main.IsOn(t) ? "on now" : "off now");
                rows.Add(r);
            }
            _list.SetRows(rows, keepScroll);
            UpdateRunButton();
        }

        private void RunTicked()
        {
            List<Tweak> list = Ticked();
            if (list.Count == 0) return;

            List<string> warn = new List<string>();
            foreach (Tweak t in list)
            {
                if (t.LowersSecurity) warn.Add(t.Name + "  (switches off security)");
                else if (t.Irreversible) warn.Add(t.Name + "  (permanent)");
                else if (t.Risk == Risk.Aggressive) warn.Add(t.Name + "  (aggressive)");
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("Run the ").Append(list.Count).Append(" tweaks you ticked? Ones that are already on are skipped, clean-ups run once.");
            if (warn.Count > 0)
                sb.Append("\n\nHeads up, these have a real cost:\n   - ").Append(string.Join("\n   - ", warn.ToArray()));
            if (!Dialog.Ask(this, "Run ticked tweaks", sb.ToString(), "Run " + list.Count, "Cancel", warn.Count > 0)) return;
            Main.RunBatch("Running your list", list, false, null);
        }

        private void UndoTicked()
        {
            List<Tweak> mine = new List<Tweak>();
            int notOurs = 0;
            foreach (Tweak t in Ticked())
            {
                if (t.OneShot) continue;
                if (Engine.AppliedByUs(t)) mine.Add(t); else if (Main.IsOn(t)) notOurs++;
            }
            if (mine.Count == 0)
            {
                Dialog.Tell(this, "Nothing to undo", "None of the ticked tweaks were switched on by VekzyTweaks" +
                    (notOurs > 0 ? " (" + notOurs + " were already set that way by Windows)." : "."));
                return;
            }
            if (Dialog.Ask(this, "Undo ticked", "Switch " + mine.Count + " ticked tweaks back to how they were?" +
                    (notOurs > 0 ? "\n\n" + notOurs + " others were already like that before the app, so they're left alone." : ""),
                    "Undo " + mine.Count, "Cancel", false))
                Main.RunBatch("Undoing your list", mine, true, null);
        }

        private void SaveSelection()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "VekzyTweaks list (*.vekzy)|*.vekzy|Text file (*.txt)|*.txt";
                d.FileName = "my-tweaks.vekzy";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder sb = new StringBuilder("# VekzyTweaks list - one tweak id per line\r\n");
                foreach (Tweak t in Ticked()) sb.Append(t.Id).Append("   # ").Append(t.Name).Append("\r\n");
                File.WriteAllText(d.FileName, sb.ToString(), Encoding.UTF8);
                Main.SetStatus("Saved " + _ticked.Count + " tweaks to " + Path.GetFileName(d.FileName));
            }
        }

        private void LoadSelection()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "VekzyTweaks list (*.vekzy;*.txt)|*.vekzy;*.txt|All files|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                int found = 0, unknown = 0;
                _ticked.Clear();
                foreach (string raw in File.ReadAllLines(d.FileName))
                {
                    string line = raw;
                    int hash = line.IndexOf('#');
                    if (hash >= 0) line = line.Substring(0, hash);
                    line = line.Trim();
                    if (line.Length == 0) continue;
                    if (Main.Find(line) != null) { _ticked.Add(line); found++; }
                    else unknown++;
                }
                Persist();
                Fill(false);
                Main.SetStatus("Loaded " + found + " tweaks" + (unknown > 0 ? " (" + unknown + " ids not on this PC or this version, skipped)" : "") + ".");
            }
        }

        // ------------------------------------------------------------ share codes

        private void CopyCode()
        {
            List<Tweak> list = Ticked();
            if (list.Count == 0) { Dialog.Tell(this, "Share code", "Tick some tweaks first, then copy the code for them."); return; }
            List<string> ids = new List<string>();
            foreach (Tweak t in list) ids.Add(t.Id);
            string code = ShareCode.Encode(ids);
            try { Clipboard.SetText(code); }
            catch (Exception ex) { Dialog.Tell(this, "Share code", "Couldn't reach the clipboard: " + ex.Message); return; }
            Toast.Good(Main, "Share code copied", list.Count + " tweaks. Paste it anywhere; your friend uses \"Paste share code\".");
        }

        private void PasteCode()
        {
            string text = "";
            try { text = Clipboard.GetText(); } catch { }
            List<string> known = new List<string>();
            foreach (Tweak t in Main.Catalog) known.Add(t.Id);
            int unknown;
            List<string> ids = ShareCode.Decode(text, known, out unknown);
            if (ids == null)
            {
                Dialog.Tell(this, "Paste share code", "Copy a VekzyTweaks share code first (it starts with VKZ2:), then press this again.");
                return;
            }

            List<Tweak> found = new List<Tweak>();
            foreach (string id in ids)
            {
                Tweak t = Main.Find(id);
                if (t != null) found.Add(t); else unknown++;
            }
            if (found.Count == 0)
            {
                Dialog.Tell(this, "Paste share code", "None of the tweaks in that code exist in this version. Check the code was copied completely.");
                return;
            }

            // A code from someone else might include things you'd never pick
            // yourself. Spell those out before anything gets ticked.
            List<string> warn = new List<string>();
            foreach (Tweak t in found)
            {
                if (t.LowersSecurity) warn.Add(t.Name + "  (switches off security)");
                else if (t.Irreversible) warn.Add(t.Name + "  (permanent)");
                else if (t.Risk == Risk.Aggressive) warn.Add(t.Name + "  (aggressive)");
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("This code ticks ").Append(found.Count).Append(" tweaks. Nothing runs until you press Run ticked.");
            if (unknown > 0) sb.Append("\n\n").Append(unknown).Append(" aren't available on this PC or this version and are skipped.");
            if (warn.Count > 0) sb.Append("\n\nLook at these first, they have a real cost:\n   - ").Append(string.Join("\n   - ", warn.ToArray()));
            if (!Dialog.Ask(this, "Paste share code", sb.ToString(), "Tick them", "Cancel", warn.Count > 0)) return;

            _ticked.Clear();
            foreach (Tweak t in found) _ticked.Add(t.Id);
            Persist();
            Fill(false);
            Main.SetStatus("Ticked " + found.Count + " tweaks from a share code.");
        }

        // ---------------------------------------------------------------- layout

        protected override void DoLayout()
        {
            if (_run == null) return;
            int y = Top0;
            int cw = (Width - Gap * 3) / 4;
            int ch = Theme.D(168);
            PresetCard[] cards = { _safe, _picks, _gamer, _all };
            for (int i = 0; i < cards.Length; i++)
                cards[i].SetBounds(i * (cw + Gap), y, i == 3 ? Width - 3 * (cw + Gap) : cw, ch);

            // two rows so nothing overlaps at the minimum window width:
            // search + run/undo on top, the quick-tick helpers underneath
            y += ch + Gap + Theme.D(4);
            RightAlign(y, _undo, _run);
            _search.SetBounds(0, y + Theme.D(2), Math.Min(Theme.D(420), Math.Max(Theme.D(160), _undo.Left - Theme.D(16))), Theme.D(26));

            y += Theme.D(38);
            int x = 0;
            foreach (FlatButton b in new FlatButton[] { _tickPicks, _tickSafe, _tickAll, _tickNone, _save, _load, _copyCode, _pasteCode })
            {
                // wrap onto a second line on narrow windows instead of running off the edge
                if (x > 0 && x + b.Width > Width) { x = 0; y += Theme.D(36); }
                b.Location = new Point(x, y);
                x += b.Width + Theme.D(6);
            }

            y += Theme.D(40);
            _list.SetBounds(0, y, Width, Math.Max(0, Height - y));
        }
    }
}
