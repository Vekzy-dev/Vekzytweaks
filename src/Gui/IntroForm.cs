using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// The opening animation. A straight port of bloom3d.py: a 3D flower made of
    /// ASCII characters opens, breathes, then the wind takes it apart, and the
    /// VekzyTweaks title glitches in where it was.
    ///
    /// Everything is drawn into a raw pixel buffer instead of through GDI+
    /// DrawString - a few thousand glyphs per frame at 60 fps is too much for it.
    /// </summary>
    internal sealed class IntroForm : Form
    {
        // ----------------------------------------------------------- the scene
        private const int W = 960, H = 760;
        private const int CW = 6, CH = 10;                  // character cell, px
        private const int COLS = W / CW, ROWS = H / CH;
        private const double DURATION = 13.2;              // flower ~9.4 s, then the title
        private const double TITLE_AT = 9.2;
        private const string MESSAGE = "vekzy tweaks ";
        private static readonly string LETTERS = MESSAGE.Replace(" ", "");
        private const string TYPED = "bloom()";
        private const string RAMP = ".:;=+*xo%#&@";
        private const string GLITCH = "01<>{}[]#$%&*+=?!ABXZ";
        private const string TITLE = "VekzyTweaks";
        private const string TAGLINE = "your pc, but faster.";
        private static readonly double ELEV = 55 * Math.PI / 180;
        private const double SCALE = 265;
        private const double CY = H * 0.56;
        private const double BLOW_START = 7.6;

        private const int U = 64, V = 45;

        // n, length, width, opening angle, t0, t1, curl, azimuth, tint
        private static readonly double[,] LAYERS =
        {
            { 6, 1.00, 0.34, 80, 2.0, 5.2, 0.70, 0.00, 1.00 },
            { 6, 0.80, 0.30, 58, 2.3, 5.5, 0.50, Math.PI / 6, 0.95 },
            { 5, 0.62, 0.27, 40, 2.6, 5.8, 0.35, 0.30, 0.90 },
            { 4, 0.46, 0.24, 26, 2.9, 6.1, 0.20, 0.90, 0.85 },
        };

        // per petal
        private int P;
        private double[] pTheta, pL, pW, pOpen, pT0, pT1, pCurl, pTint, pDelay;
        // per point (petal points first, then the centre disc)
        private int NPET, N;
        private const int NC = 2600;
        private double[] jit, col, ao, delay;
        private int[] pid;
        private double[] cR, cA, cN;
        private double[] pos, nrm;
        private readonly double[] wProfile = new double[U];
        private readonly double[] uuArr = new double[U];
        private readonly double[] vvArr = new double[V];

        // camera
        private readonly double[] camD, camUp, lightN, half;
        private static readonly double[] WIND = { 1.7, 0.0, 0.75 };

        // grids
        private readonly double[] gL = new double[ROWS * COLS];
        private readonly double[] gC = new double[ROWS * COLS * 3];
        private readonly double[] gD = new double[ROWS * COLS];
        private readonly bool[] gF = new bool[ROWS * COLS];
        private readonly int[] gP = new int[ROWS * COLS];
        private readonly double[] firstOn = new double[ROWS * COLS];
        private readonly double[] settle = new double[ROWS * COLS];
        private readonly char[] msgGrid = new char[ROWS * COLS];

        // title
        private readonly bool[] titleMask = new bool[ROWS * COLS];
        private readonly bool[] titleEdge = new bool[ROWS * COLS];
        private readonly double[] titleReveal = new double[ROWS * COLS];
        private int titleRowTop, titleRowBottom;

        // ----------------------------------------------------------- rendering
        private readonly Dictionary<char, byte[]> glyphs = new Dictionary<char, byte[]>();
        private readonly byte[] frame = new byte[W * H * 4];
        private readonly float[] smallA = new float[(W / 5) * (H / 5) * 3];
        private readonly float[] smallB = new float[(W / 18) * (H / 18) * 3];
        private readonly Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppRgb);
        private readonly Random gen = new Random(5);
        private readonly Stopwatch clock = new Stopwatch();
        private readonly Timer tick = new Timer();
        private double skipAt = -1;
        private bool finished;

        public IntroForm()
        {
            Text = "VekzyTweaks";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.Black;
            ShowInTaskbar = true;
            DoubleBuffered = true;
            KeyPreview = true;
            Icon = Theme.AppIcon();

            float scale = 1f;
            using (Graphics g = CreateGraphics()) scale = g.DpiX / 96f;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            scale = Math.Min(scale, Math.Min(wa.Width / (float)W, wa.Height / (float)H) * 0.95f);
            ClientSize = new Size((int)(W * scale), (int)(H * scale));

            camD = new double[] { 0, -Math.Cos(ELEV), Math.Sin(ELEV) };
            camUp = new double[] { 0, Math.Sin(ELEV), Math.Cos(ELEV) };
            lightN = Normalize(new double[] { -0.45, -0.75, 0.9 });
            half = Normalize(new double[] { lightN[0] + camD[0], lightN[1] + camD[1], lightN[2] + camD[2] });

            BuildFlower();
            BuildGlyphs();
            BuildTitle();

            for (int i = 0; i < firstOn.Length; i++) firstOn[i] = double.PositiveInfinity;

            tick.Interval = 1;
            tick.Tick += delegate { Invalidate(); };
            KeyDown += delegate { Skip(); };
            MouseDown += delegate { Skip(); };
        }

        protected override void OnLoad(EventArgs e)
        {
            // same spot as the app window will open, so the hand-off lines up
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
            base.OnLoad(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            clock.Start();
            tick.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tick.Dispose();
                bmp.Dispose();
            }
            base.Dispose(disposing);
        }

        private void Skip()
        {
            if (skipAt < 0) skipAt = clock.Elapsed.TotalSeconds;
        }

        // ================================================================ setup

        private static double Ss(double a, double b, double x)
        {
            double k = (x - a) / (b - a);
            if (k < 0) k = 0; else if (k > 1) k = 1;
            return k * k * (3 - 2 * k);
        }

        private static double[] Normalize(double[] v)
        {
            double n = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
            return new double[] { v[0] / n, v[1] / n, v[2] / n };
        }

        private static double Normal(Random r)
        {
            // Box-Muller. numpy's generator can't be reproduced bit for bit, but the
            // distribution is what gives the scatter its look, not the exact values.
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }

        private static double Uniform(Random r, double a, double b)
        {
            return a + (b - a) * r.NextDouble();
        }

        private void BuildFlower()
        {
            Random rng = new Random(11);

            for (int r = 0; r < ROWS; r++)
                for (int c = 0; c < COLS; c++)
                {
                    msgGrid[r * COLS + c] = MESSAGE[(r * COLS + c) % MESSAGE.Length];
                    settle[r * COLS + c] = 0.12 + rng.NextDouble() * 0.5;
                }

            for (int u = 0; u < U; u++)
            {
                uuArr[u] = u / (double)(U - 1);
                wProfile[u] = Math.Pow(Math.Max(0, Math.Sin(Math.PI * Math.Pow(uuArr[u], 1.6))), 0.7);
            }
            for (int v = 0; v < V; v++) vvArr[v] = -1 + 2.0 * v / (V - 1);

            List<double[]> petals = new List<double[]>();
            for (int li = 0; li < LAYERS.GetLength(0); li++)
            {
                int n = (int)LAYERS[li, 0];
                for (int k = 0; k < n; k++)
                {
                    petals.Add(new double[]
                    {
                        LAYERS[li, 7] + 2 * Math.PI * k / n + Uniform(rng, -0.08, 0.08),
                        LAYERS[li, 1] * Uniform(rng, 0.95, 1.05),
                        LAYERS[li, 2],
                        LAYERS[li, 3] * Math.PI / 180,
                        LAYERS[li, 4] + Uniform(rng, -0.1, 0.1),
                        LAYERS[li, 5],
                        LAYERS[li, 6],
                        LAYERS[li, 8] * Uniform(rng, 0.8, 1.1),
                        BLOW_START + 0.22 * li + Uniform(rng, 0, 0.35)
                    });
                }
            }

            P = petals.Count;
            pTheta = new double[P]; pL = new double[P]; pW = new double[P]; pOpen = new double[P];
            pT0 = new double[P]; pT1 = new double[P]; pCurl = new double[P]; pTint = new double[P]; pDelay = new double[P];
            for (int p = 0; p < P; p++)
            {
                double[] d = petals[p];
                pTheta[p] = d[0]; pL[p] = d[1]; pW[p] = d[2]; pOpen[p] = d[3];
                pT0[p] = d[4]; pT1[p] = d[5]; pCurl[p] = d[6]; pTint[p] = d[7]; pDelay[p] = d[8];
            }

            NPET = P * U * V;
            N = NPET + NC;
            jit = new double[N * 3];
            col = new double[N * 3];
            ao = new double[N];
            delay = new double[N];
            pid = new int[N];
            pos = new double[N * 3];
            nrm = new double[N * 3];

            // colour runs along the petal: deep rose at the base to pale pink at the tip
            double[,] stops = { { 0.70, 0.02, 0.20 }, { 1.00, 0.12, 0.38 }, { 1.00, 0.42, 0.62 }, { 1.00, 0.80, 0.84 } };
            double[] ucol = new double[U * 3];
            for (int u = 0; u < U; u++)
            {
                double cu = uuArr[u] * (stops.GetLength(0) - 1);
                int i0 = Math.Min((int)cu, stops.GetLength(0) - 2);
                double fr = cu - i0;
                for (int ch = 0; ch < 3; ch++) ucol[u * 3 + ch] = stops[i0, ch] * (1 - fr) + stops[i0 + 1, ch] * fr;
            }

            for (int p = 0; p < P; p++)
                for (int u = 0; u < U; u++)
                    for (int v = 0; v < V; v++)
                    {
                        int i = (p * U + u) * V + v;
                        jit[i * 3] = Normal(rng) * 0.6;
                        jit[i * 3 + 1] = Normal(rng) * 0.6;
                        jit[i * 3 + 2] = Normal(rng) * 0.9;
                        pid[i] = rng.Next(10000);
                        for (int ch = 0; ch < 3; ch++) col[i * 3 + ch] = ucol[u * 3 + ch] * pTint[p];
                        ao[i] = (0.25 + 0.75 * Math.Pow(uuArr[u], 0.8)) * (1 - 0.35 * Math.Pow(Math.Abs(vvArr[v]), 3));
                        delay[i] = pDelay[p];
                    }

            // the golden centre, laid out on a sunflower spiral
            cR = new double[NC]; cA = new double[NC]; cN = new double[NC * 3];
            for (int k = 0; k < NC; k++)
            {
                int i = NPET + k;
                cR[k] = Math.Sqrt((k + 0.5) / NC);
                cA[k] = k * 2.39996323;
                jit[i * 3] = Normal(rng) * 0.5;
                jit[i * 3 + 1] = Normal(rng) * 0.5;
                jit[i * 3 + 2] = Normal(rng) * 0.9;
                pid[i] = rng.Next(10000);
                col[i * 3] = 1.0;
                col[i * 3 + 1] = 0.85 * (1 - cR[k]) + 0.45 * cR[k];
                col[i * 3 + 2] = 0.35 * (1 - cR[k]) + 0.08 * cR[k];
                ao[i] = 1;
                delay[i] = BLOW_START + 1.15;
                double[] n = Normalize(new double[] { Math.Cos(cA[k]) * cR[k] * 0.7, Math.Sin(cA[k]) * cR[k] * 0.7, 1 });
                cN[k * 3] = n[0]; cN[k * 3 + 1] = n[1]; cN[k * 3 + 2] = n[2];
            }
        }

        private void BuildGlyphs()
        {
            string all = RAMP + GLITCH + MESSAGE + TYPED + TITLE + TAGLINE + "-/|\\_" +
                         TITLE.ToUpperInvariant() + TITLE.ToLowerInvariant();
            using (Font f = new Font("Consolas", 10f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Bitmap b = new Bitmap(CW, CH, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(b))
            using (StringFormat sf = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                foreach (char c in all)
                {
                    if (glyphs.ContainsKey(c) || c == ' ') continue;
                    g.Clear(Color.Black);
                    SizeF sz = g.MeasureString(c.ToString(), f, 100, sf);
                    g.DrawString(c.ToString(), f, Brushes.White, (CW - sz.Width) / 2f, (CH - sz.Height) / 2f, sf);
                    byte[] mask = new byte[CW * CH];
                    for (int y = 0; y < CH; y++)
                        for (int x = 0; x < CW; x++)
                            mask[y * CW + x] = b.GetPixel(x, y).R;
                    glyphs[c] = mask;
                }
            }
        }

        /// <summary>
        /// Rasterises the title into the character grid. It's drawn at full pixel
        /// size first, then a cell counts as "ink" when the text covers enough of
        /// it. Two lines, because one line of eleven letters across 160 columns
        /// comes out too blocky to read.
        /// </summary>
        private void BuildTitle()
        {
            string family = "Segoe UI Black";
            using (Font probe = new Font(family, 10f))
                if (!string.Equals(probe.Name, family, StringComparison.OrdinalIgnoreCase)) family = "Arial Black";

            string[] lines = { "Vekzy", "Tweaks" };
            using (Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(b))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float em = 260f;
                Font f = null;
                float lineH = 0, widest = 0;
                while (true)
                {
                    if (f != null) f.Dispose();
                    f = new Font(family, em, FontStyle.Regular, GraphicsUnit.Pixel);
                    widest = 0;
                    for (int i = 0; i < lines.Length; i++)
                        widest = Math.Max(widest, g.MeasureString(lines[i], f, 10000, StringFormat.GenericTypographic).Width);
                    lineH = em * 1.1f;
                    if ((widest <= W * 0.80f && lineH * lines.Length <= H * 0.64f) || em < 20) break;
                    em -= 4f;
                }
                g.Clear(Color.Black);
                float top = H * 0.47f - lineH * lines.Length / 2f - em * 0.12f;
                for (int i = 0; i < lines.Length; i++)
                {
                    float w = g.MeasureString(lines[i], f, 10000, StringFormat.GenericTypographic).Width;
                    g.DrawString(lines[i], f, Brushes.White, (W - w) / 2f, top + i * lineH, StringFormat.GenericTypographic);
                }
                f.Dispose();

                BitmapData bd = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                byte[] px = new byte[bd.Stride * H];
                Marshal.Copy(bd.Scan0, px, 0, px.Length);
                int stride = bd.Stride;
                b.UnlockBits(bd);

                titleRowTop = ROWS; titleRowBottom = 0;
                for (int r = 0; r < ROWS; r++)
                    for (int c = 0; c < COLS; c++)
                    {
                        int sum = 0;
                        for (int y = 0; y < CH; y++)
                            for (int x = 0; x < CW; x++)
                                sum += px[(r * CH + y) * stride + (c * CW + x) * 4 + 2];
                        if (sum > CW * CH * 255 * 0.42)
                        {
                            titleMask[r * COLS + c] = true;
                            titleRowTop = Math.Min(titleRowTop, r);
                            titleRowBottom = Math.Max(titleRowBottom, r);
                        }
                    }
            }

            Random rng = new Random(23);
            for (int r = 0; r < ROWS; r++)
                for (int c = 0; c < COLS; c++)
                {
                    int i = r * COLS + c;
                    if (!titleMask[i]) continue;
                    bool edge = c == 0 || c == COLS - 1 || r == 0 || r == ROWS - 1 ||
                                !titleMask[i - 1] || !titleMask[i + 1] || !titleMask[i - COLS] || !titleMask[i + COLS];
                    titleEdge[i] = edge;
                    titleReveal[i] = TITLE_AT + c / (double)COLS * 0.9 + rng.NextDouble() * 0.3;
                }
        }

        // ================================================================ geometry

        private void Petals(double t)
        {
            double du = 1.0 / (U - 1);
            double r6 = 6 * Math.PI / 180;
            double[] phi = new double[U], rho = new double[U], z = new double[U];

            for (int p = 0; p < P; p++)
            {
                double prog = Ss(pT0[p], pT1[p], t);
                double alpha = r6 + (pOpen[p] - r6) * prog;
                double curl = pCurl[p] * prog;
                double ct = Math.Cos(pTheta[p]), st = Math.Sin(pTheta[p]);
                double sr = 0, sz = 0;
                for (int u = 0; u < U; u++)
                {
                    double uu = uuArr[u];
                    phi[u] = alpha * (0.25 + 0.75 * uu) + curl * uu * uu;
                    sr += Math.Sin(phi[u]) * du * pL[p];
                    sz += Math.Cos(phi[u]) * du * pL[p];
                    rho[u] = sr;
                    z[u] = sz;
                }
                for (int u = 0; u < U; u++)
                {
                    double w = pW[p] * wProfile[u];
                    double cp = Math.Cos(phi[u]), sp = Math.Sin(phi[u]);
                    for (int v = 0; v < V; v++)
                    {
                        double vv = vvArr[v];
                        double offT = vv * w;
                        double offN = 0.55 * vv * vv * w;
                        double R = 0.04 + rho[u] - offN * cp;
                        double Z = z[u] + offN * sp;
                        int i = ((p * U + u) * V + v) * 3;
                        pos[i] = R * ct - offT * st;
                        pos[i + 1] = R * st + offT * ct;
                        pos[i + 2] = Z;
                    }
                }
                // normals from the surface gradient, same as np.gradient + cross
                for (int u = 0; u < U; u++)
                {
                    int ua = u == 0 ? 0 : u - 1, ub = u == U - 1 ? U - 1 : u + 1;
                    double fu = (ub - ua) == 2 ? 0.5 : 1.0;
                    for (int v = 0; v < V; v++)
                    {
                        int va = v == 0 ? 0 : v - 1, vb = v == V - 1 ? V - 1 : v + 1;
                        double fv = (vb - va) == 2 ? 0.5 : 1.0;
                        int ia = ((p * U + ua) * V + v) * 3, ib = ((p * U + ub) * V + v) * 3;
                        int ja = ((p * U + u) * V + va) * 3, jb = ((p * U + u) * V + vb) * 3;
                        double gx = (pos[ib] - pos[ia]) * fu, gy = (pos[ib + 1] - pos[ia + 1]) * fu, gz = (pos[ib + 2] - pos[ia + 2]) * fu;
                        double hx = (pos[jb] - pos[ja]) * fv, hy = (pos[jb + 1] - pos[ja + 1]) * fv, hz = (pos[jb + 2] - pos[ja + 2]) * fv;
                        double nx = gy * hz - gz * hy, ny = gz * hx - gx * hz, nz = gx * hy - gy * hx;
                        double nl = Math.Sqrt(nx * nx + ny * ny + nz * nz) + 1e-9;
                        int i = ((p * U + u) * V + v) * 3;
                        nrm[i] = nx / nl; nrm[i + 1] = ny / nl; nrm[i + 2] = nz / nl;
                    }
                }
            }

            double grow = Ss(3.0, 5.5, t);
            double rc = 0.17 * grow;
            for (int k = 0; k < NC; k++)
            {
                int i = (NPET + k) * 3;
                double r = cR[k] * rc;
                pos[i] = r * Math.Cos(cA[k]);
                pos[i + 1] = r * Math.Sin(cA[k]);
                pos[i + 2] = 0.10 + 0.10 * (1 - cR[k] * cR[k]) * grow;
                nrm[i] = cN[k * 3]; nrm[i + 1] = cN[k * 3 + 1]; nrm[i + 2] = cN[k * 3 + 2];
            }
        }

        private bool Rasterize(double t)
        {
            double s = Ss(0.9, 2.6, t) * (1 + 0.02 * Math.Sin(2 * Math.PI * (t - 6) / 2.4) * Ss(6, 6.8, t));
            for (int i = 0; i < gL.Length; i++)
            {
                gL[i] = 0; gD[i] = double.NegativeInfinity; gF[i] = false; gP[i] = 0;
            }
            if (s <= 0) return false;

            Petals(t);

            double yaw = 0.4 + 0.32 * t;
            double cy = Math.Cos(yaw), sy = Math.Sin(yaw);

            for (int i = 0; i < N; i++)
            {
                double tau = Math.Max(0, t - delay[i]);
                double brk = Math.Max(0, tau - 0.3);
                bool keep = brk == 0 || pid[i] % 9 == 0;
                double fade = keep ? Math.Min(1, Math.Max(0, 1 - tau / 1.5)) : 0;
                if (fade <= 0) continue;

                int j = i * 3;
                double x = pos[j] * s, y = pos[j + 1] * s, z = pos[j + 2] * s;
                double px = cy * x - sy * y, py = sy * x + cy * y, pz = z;
                double nx = cy * nrm[j] - sy * nrm[j + 1], ny = sy * nrm[j] + cy * nrm[j + 1], nz = nrm[j + 2];

                double wind = tau * tau * 1.5, scat = brk * Math.Sqrt(brk) * 0.9;
                px += WIND[0] * wind + jit[j] * scat;
                py += WIND[1] * wind + jit[j + 1] * scat;
                pz += WIND[2] * wind + jit[j + 2] * scat;
                pz += 0.1 * Math.Sin(tau * 5 + pid[i] % 7) * brk;

                double depth = px * camD[0] + py * camD[1] + pz * camD[2];
                double nd = nx * camD[0] + ny * camD[1] + nz * camD[2];
                if (nd < 0) { nx = -nx; ny = -ny; nz = -nz; nd = -nd; }

                double diff = Math.Max(0, nx * lightN[0] + ny * lightN[1] + nz * lightN[2]);
                double sp = Math.Max(0, nx * half[0] + ny * half[1] + nz * half[2]);
                double s2 = sp * sp, s4 = s2 * s2, s8 = s4 * s4, s16 = s8 * s8, spec = s16 * s8;
                double lum = (0.25 + 0.95 * diff + 0.3 * (1 - nd) * (1 - nd)) * (0.35 + 0.65 * ao[i]);
                double dof = 0.55 + 0.45 * Math.Min(1, Math.Max(0, (depth + 0.8) / 1.6));
                double lumt = Math.Min(1, Math.Max(0, (lum + 0.45 * spec) * dof * fade));

                double k = 5.0 / (5.0 - depth);
                double sxp = px * k;
                double syp = (px * camUp[0] + py * camUp[1] + pz * camUp[2]) * k;
                int c = (int)((W / 2 + sxp * SCALE) / CW);
                int r = (int)((CY - syp * SCALE) / CH);
                if (c < 0 || c >= COLS || r < 0 || r >= ROWS) continue;

                int cell = r * COLS + c;
                if (depth <= gD[cell]) continue;       // something nearer already owns this cell
                gD[cell] = depth;
                gL[cell] = lumt;
                double m = dof * fade;
                gC[cell * 3] = (col[j] * lum * 1.2 + 0.45 * spec) * m;
                gC[cell * 3 + 1] = (col[j + 1] * lum * 1.2 + 0.45 * spec) * m;
                gC[cell * 3 + 2] = (col[j + 2] * lum * 1.2 + 0.45 * spec) * m;
                gF[cell] = brk > 0;
                gP[cell] = pid[i];
            }
            return true;
        }

        // ================================================================ drawing

        private void Glyph(char ch, int col, int row, int r, int g, int b)
        {
            byte[] m;
            if (col < 0 || col >= COLS || row < 0 || row >= ROWS) return;   // off-grid text on small layouts
            if (!glyphs.TryGetValue(ch, out m)) return;
            int x0 = col * CW, y0 = row * CH;
            for (int y = 0; y < CH; y++)
            {
                int o = ((y0 + y) * W + x0) * 4;
                for (int x = 0; x < CW; x++, o += 4)
                {
                    int a = m[y * CW + x];
                    if (a == 0) continue;
                    frame[o] = (byte)(b * a / 255);
                    frame[o + 1] = (byte)(g * a / 255);
                    frame[o + 2] = (byte)(r * a / 255);
                }
            }
        }

        private static int Q(double v)
        {
            // clip, then quantise to steps of 10 like the original
            if (v < 0) v = 0; else if (v > 1) v = 1;
            return ((int)(v * 255)) / 10 * 10;
        }

        private void DrawFlower(double t)
        {
            if (!Rasterize(t)) return;

            for (int r = 0; r < ROWS; r++)
            {
                for (int c = 0; c < COLS; c++)
                {
                    int i = r * COLS + c;
                    bool filled = gL[i] > 0.03;
                    if (!filled) { firstOn[i] = double.PositiveInfinity; continue; }

                    // edges: big depth jumps between neighbours get a line character
                    double F = gD[i];
                    double right = c + 1 < COLS && gL[i + 1] > 0.03 ? gD[i + 1] : -3;
                    double left = c > 0 && gL[i - 1] > 0.03 ? gD[i - 1] : -3;
                    double down = r + 1 < ROWS && gL[i + COLS] > 0.03 ? gD[i + COLS] : -3;
                    double up = r > 0 && gL[i - COLS] > 0.03 ? gD[i - COLS] : -3;
                    double jump = Math.Max(Math.Max(Math.Abs(F - right), Math.Abs(F - left)), Math.Max(Math.Abs(F - down), Math.Abs(F - up)));
                    double nbMax = Math.Max(Math.Max(right, left), Math.Max(down, up));
                    bool edge = jump > 0.35 && (jump > 2.0 || F >= nbMax) && !gF[i];

                    char ch;
                    if (gF[i]) ch = LETTERS[gP[i] % LETTERS.Length];
                    else if (edge)
                    {
                        double gx = (right - left) / CW, gy = (down - up) / CH;
                        double a = Math.Atan2(-gx, -gy) * 180 / Math.PI;
                        a = ((a % 180) + 180) % 180;
                        ch = (a < 22.5 || a >= 157.5) ? '-' : a < 67.5 ? '/' : a < 112.5 ? '|' : '\\';
                    }
                    else if (gL[i] > 0.86) ch = msgGrid[i];
                    else ch = RAMP[Math.Min(RAMP.Length - 1, Math.Max(0, (int)(gL[i] * (RAMP.Length - 1))))];

                    double cr = gC[i * 3], cg = gC[i * 3 + 1], cb = gC[i * 3 + 2];
                    if (edge) { cr = cr * 1.25 + 0.06; cg = cg * 1.25 + 0.06; cb = cb * 1.25 + 0.06; }

                    if (t < 5.5)
                    {
                        if (double.IsInfinity(firstOn[i])) firstOn[i] = t;
                        if (t - firstOn[i] < settle[i])
                        {
                            cr = cr * 0.5 + 0.45; cg = cg * 0.5 + 0.45; cb = cb * 0.5 + 0.45;
                            ch = GLITCH[gen.Next(GLITCH.Length)];
                        }
                    }

                    if (ch == ' ') continue;
                    int R = Q(cr), G = Q(cg), B = Q(cb);
                    if (R == 0 && G == 0 && B == 0) continue;
                    Glyph(ch, c, r, R, G, B);
                }
            }
        }

        private void DrawText(double t)
        {
            int row = (int)(CY / CH);
            bool blink = (t * 2.2) % 1 < 0.55;
            int c0 = COLS / 2 - TYPED.Length / 2;

            if (t < 0.3)
            {
                if (blink) Glyph('_', COLS / 2, row, 220, 230, 255);
            }
            else if (t < 0.85)
            {
                int n = Math.Min(TYPED.Length, (int)((t - 0.3) / 0.55 * TYPED.Length) + 1);
                for (int i = 0; i < n; i++) Glyph(TYPED[i], c0 + i, row, 220, 230, 255);
                Glyph('_', c0 + n, row, 220, 230, 255);
            }
            else if (t < 1.3)
            {
                double f = 1 - (t - 0.85) / 0.45;
                for (int i = 0; i < TYPED.Length; i++)
                {
                    char ch = TYPED[i];
                    if (gen.NextDouble() < 0.6) ch = GLITCH[gen.Next(GLITCH.Length)];
                    if (gen.NextDouble() < f)
                    {
                        int v = (int)(255 * f);
                        Glyph(ch, c0 + i, row, v, (int)(v * 0.6), (int)(v * 0.75));
                    }
                }
            }
        }

        private void DrawTitle(double t)
        {
            if (t < TITLE_AT) return;
            const string fill = "VEKZYTWEAKS";

            for (int r = titleRowTop; r <= titleRowBottom; r++)
            {
                for (int c = 0; c < COLS; c++)
                {
                    int i = r * COLS + c;
                    if (!titleMask[i] || t < titleReveal[i]) continue;

                    // gradient across the word, same stops as the petals
                    double x = c / (double)COLS;
                    double cr = 1.0, cg, cb;
                    if (x < 0.3) { double k = x / 0.3; cr = 0.70 + 0.30 * k; cg = 0.02 + 0.10 * k; cb = 0.20 + 0.18 * k; }
                    else if (x < 0.65) { double k = (x - 0.3) / 0.35; cg = 0.12 + 0.30 * k; cb = 0.38 + 0.24 * k; }
                    else { double k = (x - 0.65) / 0.35; cg = 0.42 + 0.38 * k; cb = 0.62 + 0.22 * k; }

                    double shimmer = 0.78 + 0.22 * Math.Sin(t * 3.2 - c * 0.12 + r * 0.3);
                    double vert = 1.05 - 0.35 * (r - titleRowTop) / Math.Max(1.0, titleRowBottom - titleRowTop);
                    double m = shimmer * vert;
                    cr *= m; cg *= m; cb *= m;

                    char ch;
                    if (titleEdge[i]) { ch = '#'; cr = cr * 1.2 + 0.08; cg = cg * 1.2 + 0.08; cb = cb * 1.2 + 0.08; }
                    else ch = fill[(r * 7 + c) % fill.Length];

                    if (t - titleReveal[i] < 0.35)
                    {
                        ch = GLITCH[gen.Next(GLITCH.Length)];
                        cr = cr * 0.5 + 0.45; cg = cg * 0.5 + 0.45; cb = cb * 0.5 + 0.45;
                    }
                    Glyph(ch, c, r, Q(cr), Q(cg), Q(cb));
                }
            }

            // tagline types itself out under the word
            double tl = TITLE_AT + 1.2;
            if (t > tl)
            {
                int row = titleRowBottom + 3;
                int c0 = COLS / 2 - TAGLINE.Length / 2;
                int n = Math.Min(TAGLINE.Length, (int)((t - tl) / 0.9 * TAGLINE.Length));
                for (int i = 0; i < n; i++) Glyph(TAGLINE[i], c0 + i, row, 200, 190, 210);
                if ((t * 2.2) % 1 < 0.55) Glyph('_', c0 + n, row, 220, 230, 255);
            }
        }

        /// <summary>
        /// The glow. Shrink the frame, blow it back up with bilinear filtering, add
        /// it on top. Twice: a tight halo and a wide one.
        /// </summary>
        private void Bloom(float[] small, int div)
        {
            int sw = W / div, sh = H / div;
            for (int y = 0; y < sh; y++)
            {
                int ya = y * H / sh, yb = (y + 1) * H / sh;
                for (int x = 0; x < sw; x++)
                {
                    int xa = x * W / sw, xb = (x + 1) * W / sw;
                    float r = 0, g = 0, b = 0;
                    for (int yy = ya; yy < yb; yy++)
                    {
                        int o = (yy * W + xa) * 4;
                        for (int xx = xa; xx < xb; xx++, o += 4)
                        {
                            b += frame[o]; g += frame[o + 1]; r += frame[o + 2];
                        }
                    }
                    float n = (yb - ya) * (xb - xa);
                    int s = (y * sw + x) * 3;
                    small[s] = r / n; small[s + 1] = g / n; small[s + 2] = b / n;
                }
            }

            Parallel.For(0, H, delegate(int y)
            {
                float fy = (y + 0.5f) * sh / H - 0.5f;
                if (fy < 0) fy = 0;
                int y0 = Math.Min((int)fy, sh - 1), y1 = Math.Min(y0 + 1, sh - 1);
                float ty = fy - y0;
                for (int x = 0; x < W; x++)
                {
                    float fx = (x + 0.5f) * sw / W - 0.5f;
                    if (fx < 0) fx = 0;
                    int x0 = Math.Min((int)fx, sw - 1), x1 = Math.Min(x0 + 1, sw - 1);
                    float tx = fx - x0;
                    int a = (y0 * sw + x0) * 3, b = (y0 * sw + x1) * 3, c = (y1 * sw + x0) * 3, d = (y1 * sw + x1) * 3;
                    int o = (y * W + x) * 4;
                    for (int ch = 0; ch < 3; ch++)
                    {
                        float top = small[a + ch] + (small[b + ch] - small[a + ch]) * tx;
                        float bot = small[c + ch] + (small[d + ch] - small[c + ch]) * tx;
                        float v = top + (bot - top) * ty;
                        int di = o + 2 - ch;      // small is RGB, frame is BGR
                        int sum = frame[di] + (int)v;
                        frame[di] = (byte)(sum > 255 ? 255 : sum);
                    }
                }
            });
        }

        private void Render(double t)
        {
            Array.Clear(frame, 0, frame.Length);
            if (t < 10.6) DrawFlower(t);
            DrawText(t);
            DrawTitle(t);
            Bloom(smallA, 5);
            Bloom(smallB, 18);

            // fade out at the end, or quickly if the user skipped
            double fade = 1;
            if (skipAt >= 0) fade = Math.Max(0, 1 - (clock.Elapsed.TotalSeconds - skipAt) / 0.35);
            fade = Math.Min(fade, Math.Max(0, Math.Min(1, (DURATION - t) / 0.6)));
            if (fade < 1)
            {
                int f = (int)(fade * 256);
                for (int i = 0; i < frame.Length; i++) frame[i] = (byte)(frame[i] * f >> 8);
            }

            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                if (bd.Stride == W * 4) Marshal.Copy(frame, 0, bd.Scan0, frame.Length);
                else
                    for (int y = 0; y < H; y++)
                        Marshal.Copy(frame, y * W * 4, bd.Scan0 + y * bd.Stride, W * 4);
            }
            finally { bmp.UnlockBits(bd); }

            if (!finished && (t >= DURATION || fade <= 0))
            {
                finished = true;
                BeginInvoke(new MethodInvoker(Close));
            }
        }

        /// <summary>
        /// One frame of the bloom, fully open (t = 6.3 s), cropped to the flower.
        /// Used as artwork in the sidebar. The form is never shown.
        /// </summary>
        public static Bitmap RenderStill()
        {
            using (IntroForm f = new IntroForm())
            {
                f.Render(6.3);
                Rectangle box = Rectangle.Empty;
                BitmapData bd = f.bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                byte[] px = new byte[bd.Stride * H];
                Marshal.Copy(bd.Scan0, px, 0, px.Length);
                f.bmp.UnlockBits(bd);
                int x0 = W, y0 = H, x1 = 0, y1 = 0;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int o = y * bd.Stride + x * 4;
                        if (px[o] + px[o + 1] + px[o + 2] < 60) continue;
                        if (x < x0) x0 = x; if (x > x1) x1 = x;
                        if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
                if (x1 <= x0 || y1 <= y0) box = new Rectangle(0, 0, W, H);
                else box = Rectangle.FromLTRB(Math.Max(0, x0 - 10), Math.Max(0, y0 - 10), Math.Min(W, x1 + 10), Math.Min(H, y1 + 10));
                return f.bmp.Clone(box, PixelFormat.Format32bppRgb);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            double t = clock.Elapsed.TotalSeconds;
            Render(t);
            Graphics g = e.Graphics;
            if (ClientSize.Width == W && ClientSize.Height == H) g.DrawImageUnscaled(bmp, 0, 0);
            else
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(bmp, new Rectangle(Point.Empty, ClientSize));
            }

            if (t > 1.5 && skipAt < 0)
                TextRenderer.DrawText(g, "click to skip", Theme.Small,
                    new Rectangle(0, ClientSize.Height - 28, ClientSize.Width - 14, 20),
                    Color.FromArgb(70, 66, 80), TextFormatFlags.Right);
        }
    }
}
