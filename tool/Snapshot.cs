using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

/// <summary>Old photos of landmarks, taken from an aeroplane over the scan and taped where the map is empty.</summary>
static class Snapshot
{
    /// <param name="heights">What is seen from outside, in metres.</param>
    /// <param name="used">Everything that should not be covered.</param>
    /// <param name="empty">Where there is nothing at all, not even a wood. Photos may lie there in the middle of the sheet too.</param>
    /// <param name="written">Where notes stand in the margins.</param>
    public static void Stick(Bitmap sheet, byte[] photo, float[] heights, Grid g, int border, float perMetre, string name, bool[] used, bool[] empty, List<RectangleF> written, List<Shot> shots)
    {
        uint seed = 77; foreach (char c in name) seed = seed * 31 + c; var random = new Random((int)(seed & 0x7fffffff));
        int size = Math.Max(g.W, g.H), side = (int)(.105f * size), wide = side + 2 * (side / 14), high = side + side / 14 + side / 5, step = Math.Max(1, side / 12), dx0 = (int)(wide * .3f), dy0 = (int)(high * .3f);
        float[] full = g.Blur(g.Numbers(i => used[i] ? 1 : 0), wide / 3), bare = g.Blur(g.Numbers(i => empty[i] ? 0 : 1), wide / 3); var taken = new List<RectangleF>(written);
        foreach (Shot shot in shots)
        {
            float least = float.MaxValue; PointF at = default; float mx = shot.X * g.W, my = shot.Y * g.H;
            void Try(int x, int y, float v)
            {
                if (x < 0 || y < 0 || x >= g.W || y >= g.H) return;
                v += .02f * random.NextSingle(); if (Math.Abs(x - mx) < side && Math.Abs(y - my) < side) v += 1;
                if (taken.Exists(r => r.IntersectsWith(new(x + border - wide * .62f, y + border - high * .62f, wide * 1.24f, high * 1.24f)))) v += 2;
                if (v < least) (least, at) = (v, new(x + border, y + border));
            }

            for (int x = wide; x < g.W - wide; x += step) { Try(x, dy0, full[dy0 * g.W + x]); Try(x, g.H - dy0, full[(g.H - dy0) * g.W + x]); }
            for (int y = high; y < g.H - high; y += step) { Try(dx0, y, full[y * g.W + dx0]); Try(g.W - dx0, y, full[y * g.W + g.W - dx0]); }
            for (int y = high; y < g.H - high; y += step) for (int x = wide; x < g.W - wide; x += step) { float v = bare[y * g.W + x]; if (v < .01f) Try(x, y, v - .03f); }
            // The first may cover a corner of a street, the others need free room.
            if (least > (taken.Count == written.Count ? 1 : .14f)) continue;
            taken.Add(new(at.X - wide / 2f, at.Y - high / 2f, wide, high)); One(sheet, View(photo, heights, g, perMetre, shot, side), side, at, shot.Text, size / 3000f, random);
        }
    }

    /// <summary>The scan seen from the air: from near to far, each column of the picture is filled upwards.</summary>
    static float[] View(byte[] photo, float[] heights, Grid g, float m, Shot shot, int side)
    {
        const int finer = 2; int n = side * finer; var big = new float[n * n]; float turn = shot.From * MathF.PI / 180, fx = MathF.Sin(turn), fy = -MathF.Cos(turn), back = 2.1f * shot.Reach, cx = shot.X * g.W, cy = shot.Y * g.H;
        float Height(float x, float y) => heights[Math.Clamp((int)y, 0, g.H - 1) * g.W + Math.Clamp((int)x, 0, g.W - 1)];
        var level = new List<float>(); for (int dy = -20; dy <= 20; dy++) for (int dx = -20; dx <= 20; dx++) { float h = Height(cx + dx * shot.Reach * m / 20, cy + dy * shot.Reach * m / 20); if (h > -15) level.Add(h); }
        level.Sort(); float ground = level.Count > 0 ? level[level.Count / 4] : 0, eye = ground + 1.15f * shot.Reach, focal = n * .98f, tilt = MathF.Atan2(eye - ground - 3, back), ct = MathF.Cos(tilt), st = MathF.Sin(tilt);
        Parallel.For(0, n, px =>
        {
            float a = (px - n / 2f) / focal, last = ground, top = n, far = back * 4;
            for (int y = 0; y < n; y++) big[y * n + px] = .86f - .1f * y / n;
            for (float z = back * .25f; z < far && top > 0; z += Math.Max(.25f, z * .0016f))
            {
                // Sideways grows with the way along the view, which is a little longer than the way over the ground.
                float side0 = a * (z * ct + (eye - last) * st), x = cx + (fx * (z - back) - fy * side0) * m, y = cy + (fy * (z - back) + fx * side0) * m; if (x < 0 || y < 0 || x >= g.W || y >= g.H) continue;
                float h = Height(x, y); if (h < -15) h = last; float down = eye - h, deep = z * ct + down * st, row = n / 2f + focal * (down * ct - z * st) / Math.Max(1, deep);
                int from = (int)Math.Clamp(row, 0, n), o = ((int)y * g.W + (int)x) * 3; if (from >= top) { last = h; continue; }
                float l = (photo[o] * .11f + photo[o + 1] * .59f + photo[o + 2] * .3f) / 255; l = .1f + MathF.Pow(l, .8f) * .85f; float rise = h - last; if (rise > .8f) l = l * .42f + .06f; else l *= 1 + Math.Clamp(rise * .35f, -.12f, .12f);
                float mist = Math.Clamp((z - back) / (far - back), 0, 1); l += (.78f - l) * mist * .75f;
                for (int yy = from; yy < top; yy++) big[yy * n + px] = l; top = from; last = h;
            }
        });
        var view = new float[side * side]; Parallel.For(0, side, y => { for (int x = 0; x < side; x++) { float v = 0; for (int b = 0; b < finer; b++) for (int a = 0; a < finer; a++) v += big[(y * finer + b) * n + x * finer + a]; view[y * side + x] = v / finer / finer; } }); return view;
    }

    static void One(Bitmap sheet, float[] view, int side, PointF at, string text, float u, Random random)
    {
        int white = side / 14, foot = side / 5, wide = side + 2 * white, high = side + white + foot; float One() => random.NextSingle(); float Off(float m) => (One() * 2 - 1) * m;
        using var card = new Bitmap(wide, high, PixelFormat.Format32bppArgb); var p = new Grid(wide, high); byte[] a = new byte[wide * high * 4]; float[] fine = p.Noise(random, 1), blot = p.Noise(random, Math.Max(2, side / 14)), rough = p.Noise(random, Math.Max(1, (int)(3 * u)));
        for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++)
        {
            int i = y * wide + x, px = x - white, py = y - white; float r = 228 + blot[i] * 4 + fine[i] * 2, v = 218 + blot[i] * 4 + fine[i] * 2, b = 190 + blot[i] * 5 + fine[i] * 2;
            if (px >= 0 && py >= 0 && px < side && py < side)
            {
                float l = view[py * side + px], mx = (px - side / 2f) / side, my = (py - side / 2f) / side;
                // Faded: black became brown, white became yellow, the corners are dark.
                l = Math.Clamp(.16f + l * .84f - .7f * MathF.Pow(mx * mx + my * my, 1.3f) + fine[i] * .028f + blot[i] * .025f, 0, 1); (r, v, b) = (46 + 184 * l, 34 + 172 * l, 24 + 132 * l);
                // Where the picture came off.
                if (rough[i] > 2.35f || blot[i] > 1.9f && Math.Min(Math.Min(px, py), Math.Min(side - px, side - py)) < side * .12f) (r, v, b) = (222, 209, 178);
            }

            float rim = Math.Min(Math.Min(x, y), Math.Min(wide - 1 - x, high - 1 - y)) / u; if (rim < 5) { float k = 1 - .05f * (5 - rim); r *= k; v *= k; b *= k; }
            a[i * 4] = B(b); a[i * 4 + 1] = B(v); a[i * 4 + 2] = B(r); a[i * 4 + 3] = 255;
        }
        BitmapData bits = card.LockBits(new(0, 0, wide, high), ImageLockMode.WriteOnly, card.PixelFormat); System.Runtime.InteropServices.Marshal.Copy(a, 0, bits.Scan0, a.Length); card.UnlockBits(bits);
        using (var d = Graphics.FromImage(card))
        {
            d.SmoothingMode = SmoothingMode.AntiAlias; d.TextRenderingHint = TextRenderingHint.AntiAlias;
            using var font = new Font(FontFamily.Families.Any(f => f.Name == "Ink Free") ? "Ink Free" : "Segoe Print", foot * .55f, FontStyle.Bold, GraphicsUnit.Pixel); SizeF s = d.MeasureString(text, font); float k = Math.Min(1, wide * .92f / s.Width);
            d.TranslateTransform(wide / 2f, high - foot * .5f); d.ScaleTransform(k, k); d.RotateTransform(-1.5f); using var ink = new SolidBrush(Color.FromArgb(215, 40, 44, 84)); d.DrawString(text, font, ink, -s.Width / 2, -s.Height / 2); d.ResetTransform();
            // A crack across one corner.
            using var pale = new Pen(Color.FromArgb(170, 232, 222, 198), 1.8f * u); d.DrawCurve(pale, new PointF[] { new(wide * .62f, white), new(wide * .74f, high * .13f), new(wide * .83f, high * .22f), new(wide - white, high * .31f) });
        }

        using var draw = Graphics.FromImage(sheet); draw.SmoothingMode = SmoothingMode.AntiAlias; draw.InterpolationMode = InterpolationMode.HighQualityBicubic; draw.PixelOffsetMode = PixelOffsetMode.HighQuality;
        draw.TranslateTransform(at.X, at.Y); draw.RotateTransform(Off(7) + (One() < .5f ? 4 : -4));
        for (int k = 5; k > 0; k--) { using var shade = new SolidBrush(Color.FromArgb(20, 10, 8, 6)); draw.FillRectangle(shade, -wide / 2f + (4 - k) * u, -high / 2f + (5 - k) * u, wide + 2 * k * u, high + 2 * k * u); }
        draw.DrawImage(card, -wide / 2f, -high / 2f, wide, high);
        // Tape over two corners.
        foreach ((float x, float y, float turn) in new[] { (-wide / 2f, -high / 2f, -45f), (wide / 2f, -high / 2f, 45f) })
        {
            GraphicsState was = draw.Save(); draw.TranslateTransform(x, y); draw.RotateTransform(turn + Off(8)); float half = side * .19f, tall = side * .062f; var strip = new List<PointF>();
            for (int k = 0; k <= 6; k++) strip.Add(new(half + (k % 2) * 3.5f * u, -tall + k * tall / 3)); for (int k = 6; k >= 0; k--) strip.Add(new(-half - (k % 2) * 3.5f * u, -tall + k * tall / 3));
            using var tape = new SolidBrush(Color.FromArgb(150, 216, 192, 124)); draw.FillPolygon(tape, [.. strip]); using var rim = new Pen(Color.FromArgb(90, 150, 122, 66), 1.2f * u); draw.DrawPolygon(rim, [.. strip]); draw.Restore(was);
        }
    }

    static byte B(float v) => (byte)Math.Clamp(v, 0, 255);
}
