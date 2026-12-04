using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;

namespace FanLCD
{
    /// <summary>Draws 400x400 frames (gauge, clock, images, test pattern) and encodes them as JPEG.</summary>
    public static class Renderer
    {
        const int W = LcdDevice.Width, H = LcdDevice.Height;
        static readonly ImageCodecInfo JpegCodec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        static readonly ImageCodecInfo PngCodec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Png.Guid);
        static readonly string FontFamilyName = PickFont("Segoe UI Semibold", "Segoe UI", "Arial");

        static string PickFont(params string[] names)
        {
            using (var fonts = new InstalledFontCollection())
                foreach (var n in names)
                    if (fonts.Families.Any(f => f.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) return n;
            return FontFamily.GenericSansSerif.Name;
        }

        public static byte[] Jpeg(Bitmap bmp, int quality)
        {
            using (var ms = new MemoryStream())
            using (var p = new EncoderParameters(1))
            {
                p.Param[0] = new EncoderParameter(Encoder.Quality, (long)quality);
                bmp.Save(ms, JpegCodec, p);
                return ms.ToArray();
            }
        }

        /// <summary>JPEG under the panel's size limit (lowers quality if needed).</summary>
        public static byte[] JpegFit(Bitmap bmp, int quality)
        {
            for (int q = quality; q >= 40; q -= 10)
            {
                var data = Jpeg(bmp, q);
                if (data.Length <= LcdDevice.MaxJpeg) return data;
            }
            return Jpeg(bmp, 35);
        }

        public static byte[] BlackJpeg()
        {
            using (var b = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            using (var g = Graphics.FromImage(b)) { g.Clear(Color.Black); return Jpeg(b, 90); }
        }

        public static byte[] TransparentPng()
        {
            using (var b = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(b))
            using (var ms = new MemoryStream())
            {
                g.Clear(Color.Transparent);
                b.Save(ms, PngCodec, null);
                return ms.ToArray();
            }
        }

        /// <summary>Graphics for a frame, pre-rotated so everything drawn appears turned by <paramref name="rotate"/> degrees.</summary>
        static Graphics Prepare(Bitmap b, int rotate = 0)
        {
            var g = Graphics.FromImage(b);
            if (rotate % 360 != 0)
            {
                g.TranslateTransform(W / 2f, H / 2f);
                g.RotateTransform(rotate);
                g.TranslateTransform(-W / 2f, -H / 2f);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Black);
            return g;
        }

        /// <summary>Draws an image scaled to cover the whole screen (centre crop).</summary>
        public static void DrawCover(Graphics g, Image img, int dimPercent = 0)
        {
            float scale = Math.Max((float)W / img.Width, (float)H / img.Height);
            float w = img.Width * scale, h = img.Height * scale;
            g.DrawImage(img, (W - w) / 2, (H - h) / 2, w, h);
            if (dimPercent > 0)
                using (var dim = new SolidBrush(Color.FromArgb(Math.Min(255, dimPercent * 255 / 100), 0, 0, 0)))
                    g.FillRectangle(dim, 0, 0, W, H);
        }

        /// <summary>Theme background: picture if set, else a radial gradient (or plain black).</summary>
        static void Background(Graphics g, ScreenSettings s, Image picture)
        {
            if (picture != null) { DrawCover(g, picture, s.BackgroundDim); return; }
            if (s.Bg1.ToArgb() == s.Bg2.ToArgb())
            {
                if (s.Bg1.ToArgb() != Color.Black.ToArgb()) using (var br = new SolidBrush(s.Bg1)) g.FillRectangle(br, 0, 0, W, H);
                return;
            }
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(-60, -60, W + 120, H + 120);
                using (var br = new PathGradientBrush(path) { CenterColor = s.Bg1, SurroundColors = new[] { s.Bg2 } })
                    g.FillRectangle(br, 0, 0, W, H);
            }
        }

        static Color Hue(double h)
        {
            h = (h % 1 + 1) % 1 * 6;
            int i = (int)h; double f = h - i;
            int q = (int)(255 * (1 - f)), t = (int)(255 * f);
            switch (i)
            {
                case 0: return Color.FromArgb(255, t, 0);
                case 1: return Color.FromArgb(q, 255, 0);
                case 2: return Color.FromArgb(0, 255, t);
                case 3: return Color.FromArgb(0, q, 255);
                case 4: return Color.FromArgb(t, 0, 255);
                default: return Color.FromArgb(255, 0, q);
            }
        }

        /// <summary>Value arc with optional glow and rainbow sweep.</summary>
        /// <summary>Ring made of separate blocks; each lit block is coloured by its own position on the scale.</summary>
        static void SegmentRing(Graphics g, ScreenSettings s, RectangleF rect, double frac)
        {
            int n = s.Segments;
            float step = 270f / n, gap = Math.Min(3.5f, step * 0.3f);
            int lit = (int)Math.Round(frac * n);
            for (int k = 0; k < n; k++)
            {
                float a = 135 + k * step + gap / 2, len = step - gap;
                bool on = k < lit;
                double pos = (k + 0.5) / n;
                Color c = !on ? s.Track : s.Rainbow ? Hue(0.75 * pos) : ValueColor(s, s.Min + pos * (s.Max - s.Min));
                if (on && s.Glow)
                    using (var gp = new Pen(Color.FromArgb(50, c), s.Thickness + 12))
                        g.DrawArc(gp, rect, a, len);
                using (var p = new Pen(c, s.Thickness))
                    g.DrawArc(p, rect, a, len);
            }
        }

        /// <summary>Scale marks just inside the ring (major every 10 %, minor every 5 %) and min/max numbers under the ends.</summary>
        static void Scale(Graphics g, ScreenSettings s, RectangleF rect)
        {
            float cx = W / 2f, cy = H / 2f;
            float rIn = rect.Width / 2 - s.Thickness / 2 - 6;
            for (int i = 1; i < 20; i++) // the two end marks are left out: the min/max numbers label them, and text sits there
            {
                bool major = i % 2 == 0;
                double ang = (135 + 270.0 * i / 20) * Math.PI / 180;
                float len = major ? 14 : 7;
                float x1 = cx + (float)Math.Cos(ang) * rIn, y1 = cy + (float)Math.Sin(ang) * rIn;
                float x2 = cx + (float)Math.Cos(ang) * (rIn - len), y2 = cy + (float)Math.Sin(ang) * (rIn - len);
                using (var p = new Pen(Color.FromArgb(major ? 200 : 120, s.Text), major ? 3f : 2f))
                    g.DrawLine(p, x1, y1, x2, y2);
            }
            float numSize = 20 * Math.Max(0.5f, Math.Min(2f, s.NumbersSize / 100f));
            using (var f = new Font(FontFamilyName, numSize, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(170, s.Text)))
            {
                float rOut = rect.Width / 2;
                double a0 = 135 * Math.PI / 180, a1 = 45 * Math.PI / 180;
                string lo = s.Min.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                string hi = s.Max.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                var fmt = StringFormat.GenericTypographic;
                var lsz = g.MeasureString(lo, f, PointF.Empty, fmt); var hsz = g.MeasureString(hi, f, PointF.Empty, fmt);
                // Just below the outer corner of each ring end, so blocks and glow never touch the numbers.
                float y = cy + (float)Math.Sin(a0) * (rOut + s.Thickness / 2) + 10;
                if (y + lsz.Height > H - 4) y = H - 4 - lsz.Height;
                g.DrawString(lo, f, br, cx + (float)Math.Cos(a0) * rOut - lsz.Width / 2, y, fmt);
                g.DrawString(hi, f, br, cx + (float)Math.Cos(a1) * rOut - hsz.Width / 2, y, fmt);
            }
        }

        static void ValueArc(Graphics g, ScreenSettings s, RectangleF rect, double frac, Color color)
        {
            var cap = s.FlatEnds ? LineCap.Flat : LineCap.Round;
            float sweep = (float)(270 * frac);
            if (s.Rainbow)
            {
                int steps = Math.Max(1, (int)(sweep / 3));
                for (int k = 0; k < steps; k++)
                {
                    float a = 135 + sweep * k / steps, len = sweep / steps + 1.2f;
                    var c = Hue(0.75 * k / Math.Max(1, (270 / 3)));
                    using (var p = new Pen(c, s.Thickness) { StartCap = k == 0 ? cap : LineCap.Flat, EndCap = k == steps - 1 ? cap : LineCap.Flat })
                        g.DrawArc(p, rect, a, len);
                }
                return;
            }
            if (s.Glow)
                using (var gp = new Pen(Color.FromArgb(60, color), s.Thickness + 16) { StartCap = cap, EndCap = cap })
                    g.DrawArc(gp, rect, 135, sweep);
            using (var pen = new Pen(color, s.Thickness) { StartCap = cap, EndCap = cap })
                g.DrawArc(pen, rect, 135, sweep);
        }

        /// <summary>Centred text, shrunk if needed so it is at most maxWidth wide.</summary>
        static void FitText(Graphics g, string text, float size, Color color, float y, float maxWidth, FontStyle style = FontStyle.Regular)
        {
            if (string.IsNullOrEmpty(text)) return;
            using (var f = new Font(FontFamilyName, size, style, GraphicsUnit.Pixel))
            {
                var w = g.MeasureString(text, f, PointF.Empty, StringFormat.GenericTypographic).Width;
                if (w > maxWidth && maxWidth > 20) size = Math.Max(12, size * maxWidth / w);
            }
            CenterText(g, text, size, color, y, style);
        }

        sealed class ExtraLine { public string Label, Value, Unit; public bool LabelBold, UnitBold; public int Shift; }

        /// <summary>One extra line: "label value unit", each part regular or bold, centred, shrunk to fit maxWidth.</summary>
        static void DrawExtraLine(Graphics g, ExtraLine l, bool valueBold, float size, Color color, float y, float maxWidth)
        {
            var parts = new List<(string text, bool bold)>();
            if (!string.IsNullOrEmpty(l.Label)) parts.Add((l.Label + " ", l.LabelBold));
            parts.Add((l.Value, valueBold));
            if (!string.IsNullOrEmpty(l.Unit)) parts.Add((l.Unit, l.UnitBold));
            var fmt = StringFormat.GenericTypographic;
            float Measure(float sz)
            {
                float w = 0;
                foreach (var (t, b) in parts)
                    using (var f = new Font(FontFamilyName, sz, b ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                        w += g.MeasureString(t, f, PointF.Empty, fmt).Width + (t.EndsWith(" ") ? sz * 0.25f : 0);
                return w;
            }
            float total = Measure(size);
            if (total > maxWidth && maxWidth > 20) { size = Math.Max(12, size * maxWidth / total); total = Measure(size); }
            float x = (W - total) / 2;
            using (var br = new SolidBrush(color))
            using (var bb = new SolidBrush(Color.FromArgb(Math.Min(255, color.A + 45), color)))
                foreach (var (t, b) in parts)
                    using (var f = new Font(FontFamilyName, size, b ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        var sz = g.MeasureString(t, f, PointF.Empty, fmt);
                        g.DrawString(t, f, b ? bb : br, x, y - sz.Height / 2, fmt);
                        x += sz.Width + (t.EndsWith(" ") ? size * 0.25f : 0);
                    }
        }

        static void CenterText(Graphics g, string text, float size, Color color, float y, FontStyle style = FontStyle.Regular)
        {
            using (var f = new Font(FontFamilyName, size, style, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(color))
            {
                var sz = g.MeasureString(text, f, PointF.Empty, StringFormat.GenericTypographic);
                g.DrawString(text, f, br, (W - sz.Width) / 2, y - sz.Height / 2, StringFormat.GenericTypographic);
            }
        }

        static string Format(float? v, int decimals) =>
            v.HasValue ? v.Value.ToString(decimals == 0 ? "0" : decimals == 1 ? "0.0" : "0.00", CultureInfo.InvariantCulture) : "--";

        static Color Lerp(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        static Color ValueColor(ScreenSettings s, double v)
        {
            if (v >= s.Crit) return s.CritColor;
            if (v >= s.Warn) return Lerp(s.WarnColor, s.CritColor, (v - s.Warn) / Math.Max(1e-6, s.Crit - s.Warn));
            double fadeStart = s.Warn - (s.Warn - s.Min) * 0.25;
            if (v >= fadeStart) return Lerp(s.Accent, s.WarnColor, (v - fadeStart) / Math.Max(1e-6, s.Warn - fadeStart));
            return s.Accent;
        }

        /// <summary>Ring gauge: 270° arc, value in the middle, label above, optional second and third values below.</summary>
        public static byte[] Gauge(ScreenSettings s, float? value, float?[] extra, Image background, int quality)
        {
            using (var b = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            {
                using (var g = Prepare(b, s.Rotate))
                {
                    Background(g, s, background);
                    float thickness = s.Thickness;
                    var rect = new RectangleF(30 + thickness / 2, 30 + thickness / 2, W - 60 - thickness, H - 60 - thickness);
                    double v = value ?? s.Min;
                    double frac = Math.Max(0, Math.Min(1, (v - s.Min) / Math.Max(1e-6, s.Max - s.Min)));
                    if (!value.HasValue) frac = 0;
                    if (s.Segments > 0) SegmentRing(g, s, rect, frac);
                    else
                    {
                        var cap = s.FlatEnds ? LineCap.Flat : LineCap.Round;
                        using (var track = new Pen(s.Track, thickness) { StartCap = cap, EndCap = cap })
                            g.DrawArc(track, rect, 135, 270);
                        if (frac > 0.002) ValueArc(g, s, rect, frac, ValueColor(s, v));
                    }
                    if (s.Ticks) Scale(g, s, rect);

                    // Optional second, thinner ring inside the main one (e.g. fan RPM next to a temperature).
                    float ring2Room = 0;
                    if (!string.IsNullOrEmpty(s.Ring2Sensor))
                    {
                        float t2 = Math.Max(6, thickness * 0.38f);
                        float inset = thickness / 2 + (s.Ticks ? 26 : 10) + t2 / 2;
                        var r2 = RectangleF.Inflate(rect, -inset, -inset);
                        float? rv = extra != null && extra.Length > 3 ? extra[3] : null;
                        double f2 = rv.HasValue ? Math.Max(0, Math.Min(1, (rv.Value - s.Ring2Min) / Math.Max(1e-6, s.Ring2Max - s.Ring2Min))) : 0;
                        using (var trk = new Pen(Color.FromArgb(90, s.Track), t2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            g.DrawArc(trk, r2, 135, 270);
                        if (f2 > 0.002)
                            using (var pen = new Pen(s.Ring2Color, t2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                                g.DrawArc(pen, r2, 135, (float)(270 * f2));
                        ring2Room = t2 + (s.Ticks ? 4 : 10);
                    }

                    // Optional outer ring in the margin along the screen edge; the main ring stays where it is.
                    if (!string.IsNullOrEmpty(s.Ring3Sensor))
                    {
                        float outerEdge = 30;                                 // gap between screen edge and main ring
                        float t3 = Math.Max(5, Math.Min(14, thickness * 0.38f));
                        float gap = Math.Max(3, (outerEdge - t3) / 2);
                        float d = thickness / 2 + outerEdge - gap - t3 / 2;   // centre of the outer band, outside the main ring
                        var r3 = RectangleF.Inflate(rect, d, d);
                        float? ov = extra != null && extra.Length > 4 ? extra[4] : null;
                        double f3 = ov.HasValue ? Math.Max(0, Math.Min(1, (ov.Value - s.Ring3Min) / Math.Max(1e-6, s.Ring3Max - s.Ring3Min))) : 0;
                        using (var trk = new Pen(Color.FromArgb(90, s.Track), t3) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            g.DrawArc(trk, r3, 135, 270);
                        if (f3 > 0.002)
                            using (var pen = new Pen(s.Ring3Color, t3) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                                g.DrawArc(pen, r3, 135, (float)(270 * f3));
                    }

                    // Extra lines (2nd..4th reading). Layout adapts to how many there are.
                    var lines = new List<ExtraLine>();
                    void Add(string sensor, string label, float? val, int dec, string u, bool lb, bool ub, int shift)
                    {
                        if (!string.IsNullOrEmpty(sensor))
                            lines.Add(new ExtraLine { Label = label, Value = Format(val, dec), Unit = u, LabelBold = lb, UnitBold = ub, Shift = shift });
                    }
                    float? X(int k) => extra != null && extra.Length > k ? extra[k] : null;
                    Add(s.Sensor2, s.Label2, X(0), s.Decimals2, s.Unit2, s.LabelBold2, s.UnitBold2, s.LineShift2);
                    Add(s.Sensor3, s.Label3, X(1), s.Decimals3, s.Unit3, s.LabelBold3, s.UnitBold3, s.LineShift3);
                    Add(s.Sensor4, s.Label4, X(2), s.Decimals4, s.Unit4, s.LabelBold4, s.UnitBold4, s.LineShift4);

                    float labelY, mainY, mainSize, lineSize; float[] ys;
                    switch (lines.Count)
                    {
                        case 0: labelY = 120; mainY = 205; mainSize = 112; lineSize = 0; ys = new float[0]; break;
                        // Extra lines fill the space down to the gap between the ring ends.
                        case 1: labelY = 114; mainY = 190; mainSize = 108; lineSize = 50; ys = new[] { 300f }; break;
                        case 2: labelY = 112; mainY = 184; mainSize = 102; lineSize = 42; ys = new[] { 268f, 318f }; break;
                        default: labelY = 108; mainY = 172; mainSize = 86; lineSize = 36; ys = new[] { 246f, 292f, 338f }; break;
                    }
                    lineSize *= Math.Max(0.5f, Math.Min(1.5f, s.LineScale / 100f));
                    float Pct(int p) => Math.Max(0.5f, Math.Min(2f, p / 100f));
                    if (!s.ShowTitle || string.IsNullOrEmpty(s.Label))
                    {
                        // No title: the value moves up into its place and grows a little.
                        mainY -= lines.Count >= 3 ? 14 : 24;
                        mainSize *= 1.12f;
                    }
                    labelY += s.TitleShift; mainY += s.ValueShift;
                    for (int k = 0; k < ys.Length; k++) ys[k] += s.LinesShift + lines[k].Shift;
                    mainSize *= Pct(s.ValueSize);

                    float rMid = rect.Width / 2, rIn = rMid - thickness / 2 - (s.Ticks ? 22 : 8) - ring2Room;
                    // Widest text that fits at height y without touching the ring, its ends, or the min/max numbers.
                    float MaxWidth(float y)
                    {
                        float dy = Math.Abs(y - H / 2f);
                        if (y > H / 2f && dy > rIn * 0.68f)
                            return 2 * (rMid * 0.707f - thickness / 2 - 10 - ring2Room * 0.8f);
                        return 2 * (float)Math.Sqrt(Math.Max(0, rIn * rIn - dy * dy)) - 16;
                    }

                    if (s.ShowTitle) FitText(g, s.Label, (s.Ticks ? 32 : 38) * Pct(s.TitleSize), Color.FromArgb(200, s.Text), labelY, MaxWidth(labelY - 14), s.TitleBold ? FontStyle.Bold : FontStyle.Regular);
                    string main = Format(value, s.Decimals);
                    using (var br = new SolidBrush(s.Text))
                    using (var ubr = new SolidBrush(Color.FromArgb(210, s.Text)))
                    {
                        var fmt = StringFormat.GenericTypographic;
                        float size = mainSize, unitSize = mainSize * 0.39f * Pct(s.UnitSize);
                        for (int attempt = 0; attempt < 2; attempt++)
                        {
                            using (var big = new Font(FontFamilyName, size, FontStyle.Bold, GraphicsUnit.Pixel))
                            using (var unit = new Font(FontFamilyName, unitSize, s.UnitBold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                            {
                                var mainSz = g.MeasureString(main, big, PointF.Empty, fmt);
                                var unitSz = string.IsNullOrEmpty(s.Unit) ? SizeF.Empty : g.MeasureString(s.Unit, unit, PointF.Empty, fmt);
                                float total = mainSz.Width + (unitSz.Width > 0 ? unitSz.Width + 4 : 0);
                                float limit = MaxWidth(mainY + mainSz.Height * 0.3f);
                                if (attempt == 0 && total > limit) { float k = limit / total; size *= k; unitSize *= k; continue; }
                                float x = (W - total) / 2, y = mainY - mainSz.Height / 2;
                                g.DrawString(main, big, br, x, y, fmt);
                                if (unitSz.Width > 0) g.DrawString(s.Unit, unit, ubr, x + mainSz.Width + 4, y + size * 0.125f, fmt);
                                break;
                            }
                        }
                    }
                    for (int k = 0; k < lines.Count; k++)
                        DrawExtraLine(g, lines[k], s.LinesBold, lineSize, Color.FromArgb(190, s.Text), ys[k], MaxWidth(ys[k] + lineSize * 0.3f));
                }
                return JpegFit(b, quality);
            }
        }

        public static byte[] Clock(ScreenSettings s, Image background, int quality)
        {
            using (var b = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            {
                using (var g = Prepare(b, s.Rotate))
                {
                    Background(g, s, background);
                    var now = DateTime.Now;
                    using (var pen = new Pen(s.Track, 10)) g.DrawEllipse(pen, 25, 25, W - 50, H - 50);
                    float secSweep = (float)(360.0 * now.Second / 60.0);
                    if (s.Glow && secSweep > 0) using (var gp = new Pen(Color.FromArgb(60, s.Accent), 24)) g.DrawArc(gp, 25, 25, W - 50, H - 50, -90, secSweep);
                    if (secSweep > 0) using (var pen = new Pen(s.Accent, 10) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawArc(pen, 25, 25, W - 50, H - 50, -90, secSweep);
                    CenterText(g, now.ToString(s.Fixed24h ? "HH:mm" : "h:mm", CultureInfo.InvariantCulture), 120, s.Text, 190, FontStyle.Bold);
                    CenterText(g, now.ToString("ddd d MMM", CultureInfo.CurrentCulture), 36, Color.FromArgb(200, s.Text), 290);
                }
                return JpegFit(b, quality);
            }
        }

        public static byte[] Picture(Image img, int rotate, int quality)
        {
            using (var b = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            {
                using (var g = Prepare(b, rotate)) DrawCover(g, img);
                return JpegFit(b, quality);
            }
        }

        /// <summary>Big number + arrow pointing to the screen's "up" + serial, to identify and orient screens.</summary>
        public static byte[] Test(ScreenSettings s, int index, int quality)
        {
            using (var b = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            {
                using (var g = Prepare(b, s.Rotate))
                {
                    using (var pen = new Pen(s.Accent, 8)) g.DrawEllipse(pen, 20, 20, W - 40, H - 40);
                    using (var br = new SolidBrush(s.Accent))
                        g.FillPolygon(br, new[] { new PointF(200, 40), new PointF(240, 100), new PointF(160, 100) });
                    CenterText(g, "UP", 30, s.Text, 125);
                    CenterText(g, (index + 1).ToString(CultureInfo.InvariantCulture), 150, s.Text, 220, FontStyle.Bold);
                    FitText(g, string.IsNullOrWhiteSpace(s.Position) ? s.Name : s.Position, 30, Color.FromArgb(200, s.Text), 305, 260);
                    FitText(g, s.Serial, 20, Color.FromArgb(160, s.Text), 338, 190);
                }
                return JpegFit(b, quality);
            }
        }

        /// <summary>Decodes an animated GIF into per-frame JPEGs and delays (ms).</summary>
        public static List<(byte[] jpeg, int delayMs)> GifFrames(string path, int rotate, int quality, int maxFrames = 600)
        {
            var frames = new List<(byte[], int)>();
            using (var img = Image.FromFile(path))
            {
                var dim = new FrameDimension(img.FrameDimensionsList[0]);
                int count = Math.Min(maxFrames, img.GetFrameCount(dim));
                int[] delays = null;
                try
                {
                    var prop = img.GetPropertyItem(0x5100); // frame delays, 1/100 s each
                    delays = new int[prop.Value.Length / 4];
                    for (int i = 0; i < delays.Length; i++) delays[i] = BitConverter.ToInt32(prop.Value, i * 4) * 10;
                }
                catch { }
                for (int i = 0; i < count; i++)
                {
                    img.SelectActiveFrame(dim, i);
                    int delay = delays != null && i < delays.Length ? delays[i] : 100;
                    if (delay < 20) delay = 100; // browsers treat 0/10 ms as 100 ms
                    using (var frame = new Bitmap(img)) frames.Add((Picture(frame, rotate, quality), Math.Max(33, delay)));
                }
            }
            return frames;
        }
    }
}
