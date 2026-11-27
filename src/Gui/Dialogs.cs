using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// Dark replacements for MessageBox. A white system dialog popping up in the
    /// middle of a dark app is the first thing that makes it feel cheap.
    /// </summary>
    internal static class Dialog
    {
        public static bool Ask(IWin32Window owner, string title, string body, string yes, string no, bool danger)
        {
            bool unused = false;
            return Show(owner, title, body, yes, no, danger, null, ref unused);
        }

        /// <summary>Ask with an extra checkbox; its final state comes back through check.</summary>
        public static bool Ask(IWin32Window owner, string title, string body, string yes, string no, bool danger,
                               string checkText, ref bool check)
        {
            return Show(owner, title, body, yes, no, danger, checkText, ref check);
        }

        public static void Tell(IWin32Window owner, string title, string body)
        {
            bool unused = false;
            Show(owner, title, body, "OK", null, false, null, ref unused);
        }

        public static void Warn(IWin32Window owner, string title, string body)
        {
            bool unused = false;
            Show(owner, title, body, "OK", null, true, null, ref unused);
        }

        private static bool Show(IWin32Window owner, string title, string body, string yes, string no,
                                 bool danger, string checkText, ref bool check)
        {
            using (DarkDialog d = new DarkDialog(title, body, yes, no, danger, checkText, check))
            {
                bool ok = d.ShowDialog(owner) == DialogResult.OK;
                check = d.Checked;
                return ok;
            }
        }
    }

    internal sealed class DarkDialog : Form
    {
        private readonly CheckBox _check;
        private readonly bool _danger;

        public bool Checked { get { return _check != null && _check.Checked; } }

        public DarkDialog(string title, string body, string yes, string no, bool danger, string checkText, bool check)
        {
            _danger = danger;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Card;
            KeyPreview = true;
            Text = title;
            DoubleBuffered = true;

            int w = Theme.D(480), pad = Theme.D(24);
            int y = pad;

            Label head = new Label();
            head.Text = title;
            head.Font = Theme.Heading;
            head.ForeColor = Theme.Text;
            head.BackColor = Color.Transparent;
            head.UseMnemonic = false;
            head.SetBounds(pad, y, w - pad * 2, Theme.D(28));
            Controls.Add(head);
            y += Theme.D(38);

            // Long text (failure lists) goes in a scrolling box, short text in a label.
            Size need = TextRenderer.MeasureText(body, Theme.Body, new Size(w - pad * 2, 10000), TextFormatFlags.WordBreak);
            int maxBody = Theme.D(340);
            if (need.Height > maxBody)
            {
                TextBox tb = new TextBox();
                tb.Multiline = true;
                tb.ReadOnly = true;
                tb.ScrollBars = ScrollBars.Vertical;
                tb.BorderStyle = BorderStyle.None;
                tb.BackColor = Theme.Card;
                tb.ForeColor = Theme.TextDim;
                tb.Font = Theme.Body;
                tb.Text = body.Replace("\r\n", "\n").Replace("\n", "\r\n");
                tb.SetBounds(pad, y, w - pad * 2, maxBody);
                tb.HandleCreated += delegate { Theme.DarkScrollbars(tb); };
                Controls.Add(tb);
                y += maxBody + Theme.D(16);
            }
            else
            {
                Label l = new Label();
                l.Text = body;
                l.Font = Theme.Body;
                l.ForeColor = Theme.TextDim;
                l.BackColor = Color.Transparent;
                l.UseMnemonic = false;
                l.SetBounds(pad, y, w - pad * 2, need.Height + Theme.D(4));
                Controls.Add(l);
                y += need.Height + Theme.D(20);
            }

            if (checkText != null)
            {
                _check = new CheckBox();
                _check.Text = checkText;
                _check.Checked = check;
                _check.Font = Theme.Body;
                _check.ForeColor = Theme.Gold;
                _check.BackColor = Color.Transparent;
                _check.FlatStyle = FlatStyle.Flat;
                _check.UseMnemonic = false;
                // A long option has to wrap; AutoSize keeps a CheckBox on one line,
                // so size it by hand from the wrapped text height.
                int cw = w - pad * 2;
                Size ct = TextRenderer.MeasureText(checkText, Theme.Body, new Size(cw - Theme.D(24), 10000), TextFormatFlags.WordBreak);
                _check.AutoSize = false;
                _check.CheckAlign = ContentAlignment.TopLeft;
                _check.TextAlign = ContentAlignment.TopLeft;
                _check.SetBounds(pad, y, cw, ct.Height + Theme.D(6));
                Controls.Add(_check);
                y += _check.Height + Theme.D(14);
            }

            FlatButton ok = new FlatButton(yes, true);
            ok.Danger = danger && no != null;
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            int x = w - pad - ok.Width;
            ok.Location = new Point(x, y);
            Controls.Add(ok);

            if (no != null)
            {
                FlatButton cancel = new FlatButton(no, false);
                cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                cancel.Location = new Point(x - cancel.Width - Theme.D(8), y);
                Controls.Add(cancel);
            }

            ClientSize = new Size(w, y + ok.Height + pad);
            AcceptButtonClick = delegate { DialogResult = DialogResult.OK; Close(); };

            // drag anywhere to move it
            MouseDown += Drag;
            head.MouseDown += Drag;
        }

        private Action AcceptButtonClick;

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            else if (e.KeyCode == Keys.Enter) AcceptButtonClick();
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Theme.Line))
                g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            using (SolidBrush b = new SolidBrush(_danger ? Theme.Gold : Theme.Accent))
                g.FillRectangle(b, 0, 0, Width, Theme.D(3));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;    // CS_DROPSHADOW
                return cp;
            }
        }

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        private void Drag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);   // WM_NCLBUTTONDOWN, HTCAPTION
        }
    }
}
