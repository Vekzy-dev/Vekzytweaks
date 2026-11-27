using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VekzyTweaks.Gui
{
    /// <summary>
    /// The sidebar pictures. "Bloom" is a real frame of the intro: the ASCII
    /// flower fully open, recoloured to your accent and turned into a
    /// see-through image (bright characters solid, black background clear).
    /// "Flower" is the painted logo flower.
    /// </summary>
    internal static class Artwork
    {
        private static Bitmap _raw;
        private static readonly Dictionary<int, Bitmap> Tinted = new Dictionary<int, Bitmap>();

        public static bool Ready { get { return _raw != null; } }

        /// <summary>Renders the bloom frame once. ~150 ms, so it's done after the window is up.</summary>
        public static void Prepare()
        {
            if (_raw != null) return;
            try { _raw = IntroForm.RenderStill(); }
            catch (Exception ex) { Logger.Warn("bloom artwork: " + ex.Message); }
        }

        /// <summary>The bloom in your colours, with transparency, cached per palette.</summary>
        private static Bitmap Bloom(Colors c)
        {
            if (_raw == null) return null;
            int key = c.Accent.ToArgb() ^ (c.Soft.ToArgb() * 31);
            Bitmap b;
            if (Tinted.TryGetValue(key, out b)) return b;

            int w = _raw.Width, h = _raw.Height;
            b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData src = _raw.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            BitmapData dst = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            byte[] s = new byte[src.Stride * h];
            byte[] d = new byte[dst.Stride * h];
            Marshal.Copy(src.Scan0, s, 0, s.Length);

            // with the default rose accent, keep the intro's exact colours (gold centre and all)
            bool rose = c.Accent.ToArgb() == Look.PresetColor("Rose").ToArgb();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * src.Stride + x * 4, o = y * dst.Stride + x * 4;
                    int B = s[i], G = s[i + 1], R = s[i + 2];
                    int lum = Math.Max(R, Math.Max(G, B));
                    if (lum < 8) continue;
                    double t = lum / 255.0;
                    Color col;
                    if (rose) col = Color.FromArgb(R, G, B);              // the intro's own colours
                    else col = t > 0.8 ? Look.Mix(c.Soft, Color.White, (t - 0.8) * 2) : Look.Mix(c.Deep, c.Soft, t / 0.8);
                    d[o] = col.B; d[o + 1] = col.G; d[o + 2] = col.R;
                    d[o + 3] = (byte)Math.Min(255, lum * 1.25);
                }
            }
            Marshal.Copy(d, 0, dst.Scan0, d.Length);
            _raw.UnlockBits(src);
            b.UnlockBits(dst);
            Tinted[key] = b;
            return b;
        }

        /// <summary>Draws the chosen artwork into r at the given opacity (0-255).</summary>
        public static void Draw(Graphics g, RectangleF r, Look look, Colors c, int alpha)
        {
            if (look.Artwork == "None") return;
            if (look.Artwork == "Flower" || !Ready)
            {
                if (look.Artwork == "Flower") Theme.DrawFlower(g, r, c.Accent, c.Soft, c.Deep, alpha);
                return;
            }
            Bitmap b = Bloom(c);
            if (b == null) return;
            // keep the picture's shape: fit it into r, anchored bottom-right
            float scale = Math.Min(r.Width / b.Width, r.Height / b.Height);
            float w = b.Width * scale, h = b.Height * scale;
            RectangleF dest = new RectangleF(r.Right - w, r.Bottom - h, w, h);
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix m = new ColorMatrix();
                m.Matrix33 = alpha / 255f;
                ia.SetColorMatrix(m);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(b, Rectangle.Round(dest), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, ia);
            }
        }
    }
}
