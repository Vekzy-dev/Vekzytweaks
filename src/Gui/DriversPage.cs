using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// Finds every driver this PC is missing or has out of date and installs them,
    /// for all hardware, from the Windows Update driver catalogue. Also flags a
    /// graphics card that's running without its driver.
    /// </summary>
    internal sealed class DriversPage : Page
    {
        private readonly StatCard _gpu = new StatCard(), _problems = new StatCard(), _found = new StatCard();
        private readonly SwitchList _list = new SwitchList();
        private readonly FlatButton _scan, _install, _vendor;
        private List<DriverUpdate> _updates = new List<DriverUpdate>();
        private List<DeviceProblem> _bad = new List<DeviceProblem>();
        private List<GpuDriverInfo> _gpus = new List<GpuDriverInfo>();
        private bool _searched;

        public DriversPage(MainForm main) : base(main)
        {
            Title = "Drivers";
            Sub = "Finds the drivers your hardware is missing or has out of date and installs them. Signed drivers from Windows Update only.";
            _gpu.Heading = "Graphics";
            _problems.Heading = "Devices with problems";
            _found.Heading = "Drivers available";
            _found.BarColor = Theme.Good;
            _found.Set("?", "Not checked yet. \"Find drivers\" asks Windows Update; it takes about a minute.", -1);
            foreach (Control c in new Control[] { _gpu, _problems, _found, _list }) Controls.Add(c);
            _list.Empty = "Press \"Find drivers\" to check every device in this PC.";

            _scan = Button("Find drivers", false, delegate { Search(false); });
            _install = Button("Find and install all", true, delegate { Search(true); });
            _vendor = Button("Latest GPU driver", false, delegate { OpenVendor(); });
        }

        public override void OnShown()
        {
            if (!_searched) Inspect();
        }

        /// <summary>The quick local part: graphics card and Device Manager problems. No network.</summary>
        private void Inspect()
        {
            List<GpuDriverInfo> gpus = null;
            List<DeviceProblem> bad = null;
            Main.Read(delegate { gpus = Drivers.Gpus(); bad = Drivers.Problems(); }, delegate
            {
                _gpus = gpus ?? new List<GpuDriverInfo>();
                _bad = bad ?? new List<DeviceProblem>();
                ShowGpu();
                _problems.Set(_bad.Count.ToString(), _bad.Count == 0 ? "Every device has a working driver." : "Need a driver or failed to start.", -1);
                Fill();
            });
        }

        private void ShowGpu()
        {
            GpuDriverInfo main = null;
            foreach (GpuDriverInfo g in _gpus)
                if (main == null || g.NoDriver || (main.Vendor == "intel" && g.Vendor != "intel")) main = g;

            if (main == null) { _gpu.Set("-", "No graphics card found.", -1); _vendor.Visible = false; return; }
            if (main.NoDriver)
            {
                _gpu.Set("No driver!", "Windows is using its basic display driver, so the GPU isn't being used and the resolution is stuck low. Press \"Find and install all\".", -1);
                _gpu.BarColor = Theme.Bad;
            }
            else _gpu.Set(ShortName(main.Name), main.Name + "\nDriver " + main.Version, -1);

            string vendor = "";
            foreach (GpuDriverInfo g in _gpus) if (g.Vendor == "nvidia" || g.Vendor == "amd") vendor = g.Vendor;
            if (vendor == "") vendor = main.Vendor;
            _vendor.Tag = vendor;
            _vendor.Visible = Drivers.VendorPage(vendor).Length > 0;
            DoLayout();
        }

        /// <summary>"NVIDIA GeForce RTX 4060" -> "RTX 4060", so it fits the big number slot.</summary>
        private static string ShortName(string name)
        {
            string s = name;
            foreach (string junk in new string[] { "(R)", "(TM)", "(tm)", "NVIDIA ", "GeForce ", "AMD ", "Radeon(TM) ", "Intel ", "Graphics" })
                s = s.Replace(junk, "");
            s = s.Trim();
            return s.Length > 0 ? s : name;
        }

        private void Search(bool installAll)
        {
            if (installAll && !Dialog.Ask(this, "Install drivers",
                    "VekzyTweaks will ask Windows Update for every driver this PC is missing or has out of date, " +
                    "download them and install them. A restore point is made first.\n\n" +
                    "Your screen can flicker or go black for a few seconds while a graphics driver installs. That's normal.",
                    "Install drivers", "Cancel", false)) return;

            List<DriverUpdate> found = null;
            DriverInstallResult result = null;
            string rp = "";
            _scan.Enabled = _install.Enabled = false;
            _list.Empty = "Checking every device with Windows Update. This can take a minute...";
            _list.SetRows(null);

            Main.Run(installAll ? "Installing drivers" : "Finding drivers", delegate
            {
                found = Drivers.Search(delegate(string s) { Main.SetStatus(s); });
                if (installAll && found.Count > 0)
                {
                    Main.SetStatus("Making a restore point first...");
                    RestorePoint.Create(out rp);
                    result = Drivers.Install(found, delegate(string s) { Main.SetStatus(s); });
                }
            }, delegate
            {
                _scan.Enabled = _install.Enabled = true;
                _searched = true;
                if (found == null)
                {
                    _list.Empty = "Couldn't reach Windows Update. Check the internet connection and try again (the log has the details).";
                    _list.SetRows(null);
                    return;
                }
                _updates = result == null ? found : new List<DriverUpdate>();
                _found.Set(_updates.Count.ToString(), _updates.Count == 0 ? "Nothing to install. Every driver is current." : "Ready to install.", -1);
                Main.SetStatus("Ready");

                if (result != null)
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("Installed ").Append(result.Installed).Append(" drivers");
                    if (result.Failed > 0) sb.Append(", ").Append(result.Failed).Append(" failed");
                    sb.Append(".\n\n").Append(string.Join("\n", result.Lines.ToArray()));
                    if (result.RebootNeeded) sb.Append("\n\nRestart the PC to finish.");
                    Dialog.Tell(this, "Drivers", sb.ToString());
                }
                else if (installAll)
                    Dialog.Tell(this, "Drivers", "Windows Update has no newer drivers for this PC. Everything is current.");

                Inspect();
            });
        }

        private void Fill()
        {
            List<Row> rows = new List<Row>();
            foreach (DeviceProblem p in _bad)
            {
                Row r = new Row();
                r.Mode = RowMode.Info;
                r.Title = p.Name;
                r.Subtitle = p.Class.Length > 0 ? p.Class + " - " + p.Reason : p.Reason;
                r.Glyph = "";
                r.GlyphColor = Theme.Bad;
                r.Badge("PROBLEM", Theme.Bad);
                rows.Add(r);
            }
            foreach (DriverUpdate d in _updates)
            {
                Row r = new Row();
                r.Mode = RowMode.Info;
                r.Title = d.Title;
                r.Subtitle = (d.Class.Length > 0 ? d.Class : "Driver") + (d.Manufacturer.Length > 0 ? " - " + d.Manufacturer : "");
                r.Right = d.SizeMb > 0 ? d.SizeMb + " MB" : "";
                r.Glyph = "";
                r.GlyphColor = Theme.Good;
                r.Badge("AVAILABLE", Theme.Good);
                rows.Add(r);
            }
            if (_searched && rows.Count == 0) _list.Empty = "All good: no device problems and no driver updates waiting.";
            _list.SetRows(rows);
        }

        private void OpenVendor()
        {
            string url = Drivers.VendorPage(Convert.ToString(_vendor.Tag));
            if (url.Length == 0) return;
            try { Process.Start(url); } catch (Exception ex) { Logger.Warn("open " + url + ": " + ex.Message); }
        }

        protected override void DoLayout()
        {
            if (_vendor.Visible) RightAlign(Top0, _vendor, _scan, _install);
            else RightAlign(Top0, _scan, _install);
            int y = Top0 + Theme.D(48);
            int cw = (Width - Gap * 2) / 3;
            _gpu.SetBounds(0, y, cw, Theme.D(112));
            _problems.SetBounds(cw + Gap, y, cw, Theme.D(112));
            _found.SetBounds((cw + Gap) * 2, y, Width - (cw + Gap) * 2, Theme.D(112));
            y += Theme.D(112) + Gap;
            _list.SetBounds(0, y, Width, Height - y);
        }
    }
}
