using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

/// <summary>Draws everything a little crooked.</summary>
sealed class Hand
{
    public static readonly Color Dark = Color.FromArgb(34, 30, 34), Red = Color.FromArgb(158, 24, 24), Blue = Color.FromArgb(30, 42, 104);
    static readonly Color Paper = Color.FromArgb(226, 203, 158);
    static readonly string Font = FontFamily.Families.Any(f => f.Name == "Segoe Print") ? "Segoe Print" : "Comic Sans MS";
    readonly Graphics d; readonly Random random; readonly float u;

    public Hand(Graphics graphics, Random numbers, float unit)
    {
        (d, random, u) = (graphics, numbers, unit);
        d.SmoothingMode = SmoothingMode.AntiAlias; d.TextRenderingHint = TextRenderingHint.AntiAlias;
    }

    float Off(float most) => (random.NextSingle() * 2 - 1) * most;
    static PointF Turn(float x, float y, float a, float dx, float dy) => new(x + dx * MathF.Cos(a) - dy * MathF.Sin(a), y + dx * MathF.Sin(a) + dy * MathF.Cos(a));
    Pen Nib(Color c, float width) => new(c, width * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    /// <summary>A stroke from a to b that wanders a little.</summary>
    IEnumerable<PointF> Wander(PointF a, PointF b, float most)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y, size = MathF.Sqrt(dx * dx + dy * dy); int n = Math.Max(1, (int)(size / (24 * u)));
        for (int i = 0; i < n; i++) { float q = i == 0 ? Off(most * .5f) : Off(most); yield return new(a.X + dx * i / n - dy / Math.Max(size, 1) * q, a.Y + dy * i / n + dx / Math.Max(size, 1) * q); }
    }

    public void Line(PointF a, PointF b, Color c, float width) { using Pen pen = Nib(c, width); d.DrawLines(pen, [.. Wander(a, b, .9f * u), b]); }

    public void Closed(PointF[] p, Color c, float width)
    {
        if (p.Length < 3) return;
        using Pen pen = Nib(c, width); d.DrawPolygon(pen, [.. p.SelectMany((a, i) => Wander(a, p[(i + 1) % p.Length], 1.3f * u))]);
    }

    void Shape(PointF[] p, Color fill, float width) { using var b = new SolidBrush(fill); d.FillPolygon(b, p); Closed(p, Dark, width); }

    /// <summary>A container, tent or tank in its own colour.</summary>
    public void Body(PointF[] p, Color fill)
    {
        using (var shade = new SolidBrush(Color.FromArgb(70, 20, 18, 16))) d.FillPolygon(shade, [.. p.Select(q => new PointF(q.X + 2 * u, q.Y + 2 * u))]);
        using var b = new SolidBrush(Color.FromArgb(205, fill)); d.FillPolygon(b, p); Closed(p, Dark, 1.1f);
    }

    /// <summary>A small stroke across a fence.</summary>
    public void Post(float x, float y, float turn) { using Pen pen = Nib(Dark, 1); d.DrawLine(pen, Turn(x, y, turn, 0, -2.6f * u), Turn(x, y, turn, 0, 2.6f * u)); }

    public void Pebble(float x, float y)
    {
        using Pen pen = Nib(Color.FromArgb(random.Next(90, 190), Dark), 1.3f); float s = (2 + random.NextSingle() * 4.5f) * u;
        if (random.Next(4) == 0) d.DrawEllipse(pen, x, y, s, s * .7f); else { float a = random.Next(3) * 1.57f + Off(.3f); d.DrawLine(pen, x, y, x + MathF.Cos(a) * s * 1.6f, y + MathF.Sin(a) * s * 1.6f); }
    }

    public void Tuft(float x, float y)
    {
        using Pen pen = Nib(Color.FromArgb(random.Next(120, 210), 62, 74, 26), 1.3f); float s = (4 + random.NextSingle() * 3) * u;
        for (int k = -1; k <= 1; k++) d.DrawLine(pen, x + k * s * .3f, y, x + k * s * .75f, y - s * (k == 0 ? 1.1f : .8f));
    }

    public void Crack(float x, float y)
    {
        using Pen pen = Nib(Color.FromArgb(165, Dark), 1.4f); float a = random.NextSingle() * 6.3f; var p = new List<PointF> { new(x, y) };
        for (int k = 0; k < random.Next(3, 7); k++) { a += Off(.9f); x += MathF.Cos(a) * 11 * u; y += MathF.Sin(a) * 11 * u; p.Add(new(x, y)); }
        d.DrawLines(pen, [.. p]);
    }

    public void Tree(float x, float y, float r)
    {
        using var shade = new SolidBrush(Color.FromArgb(80, 24, 24, 16)); d.FillEllipse(shade, x - r * .8f, y - r * .75f, r * 2.1f, r * 2.1f);
        PointF[] Crown(float cx, float cy, float q) { int n = Math.Clamp((int)(q / (2.6f * u)), 5, 13); float start = random.NextSingle() * 6; return [.. Enumerable.Range(0, n * 2).Select(k => Turn(cx, cy, start + k * MathF.PI / n, q * (k % 2 == 0 ? 1.08f : .8f) * (1 + Off(.09f)), 0))]; }
        int tone = random.Next(-12, 13); Color C(int r0, int g0, int b0) => Color.FromArgb(r0 + tone, g0 + tone, b0 + tone / 2);
        PointF[] whole = Crown(x, y, r); using var dark = new SolidBrush(C(76, 92, 40)); d.FillClosedCurve(dark, whole); using Pen ink = Nib(Dark, Math.Clamp(r / u / 12, .8f, 1.2f));
        if (r > 8 * u)
        {
            using var middle = new SolidBrush(C(108, 126, 54)); using var bright = new SolidBrush(C(146, 160, 76)); using Pen thin = Nib(Color.FromArgb(140, 32, 40, 18), .7f);
            for (int k = 0; k < 6; k++) { float a = k * 1.05f + Off(.3f); PointF c = Turn(x - r * .06f, y - r * .06f, a, r * .52f, 0); PointF[] lobe = Crown(c.X, c.Y, r * .34f); d.FillClosedCurve(k is 3 or 4 or 5 ? bright : middle, lobe); d.DrawClosedCurve(thin, lobe); }
            PointF[] top = Crown(x - r * .1f, y - r * .1f, r * .3f); d.FillClosedCurve(bright, top); d.DrawClosedCurve(thin, top);
        }
        else { using var bright = new SolidBrush(C(136, 150, 70)); d.FillEllipse(bright, x - r * .6f, y - r * .6f, r * .85f, r * .85f); }
        d.DrawClosedCurve(ink, whole);
    }

    /// <summary>Cars, containers and huts, told apart by their size.</summary>
    public void Thing(Thing t, float perMetre)
    {
        float grow = Math.Max(1.15f, 13 * u / (t.Long * perMetre)), l = t.Long * perMetre * grow / 2, w = Math.Max(t.Wide * perMetre * grow / 2, 3.6f * u);
        PointF P(float a, float b) => Turn(t.X, t.Y, t.Turn, a * l, b * w);
        PointF[] box = [P(-1, -1), P(1, -1), P(1, 1), P(-1, 1)];
        using (var shade = new SolidBrush(Color.FromArgb(75, 20, 18, 16))) d.FillPolygon(shade, [.. box.Select(p => new PointF(p.X + 3 * u, p.Y + 3 * u))]);
        float ratio = t.Long / Math.Max(t.Wide, .5f);
        if (t.Long is > 3.4f and < 7 && ratio is > 1.6f and < 3.2f)
        {
            PointF[] body = [P(-1, -.6f), P(-.85f, -1), P(.8f, -1), P(1, -.65f), P(1, .65f), P(.8f, 1), P(-.85f, 1), P(-1, .6f)];
            Shape(body, t.Colour, 1.1f);
            using var glass = new SolidBrush(Color.FromArgb(96, 100, 100)); d.FillPolygon(glass, [P(.25f, -.72f), P(.5f, -.85f), P(.5f, .85f), P(.25f, .72f)]); d.FillPolygon(glass, [P(-.6f, -.8f), P(-.42f, -.68f), P(-.42f, .68f), P(-.6f, .8f)]); return;
        }
        Shape(box, t.Colour, 1.1f);
        if (ratio < 1.6f && t.Long < 9) { Line(P(-1, -1), P(1, 1), Dark, .8f); Line(P(-1, 1), P(1, -1), Dark, .8f); }
        else if (ratio < 1.6f) { Line(P(-1, 0), P(1, 0), Dark, .9f); }
        else { int n = Math.Clamp((int)(l / (5 * u)), 2, 12); for (int k = 1; k < n; k++) Line(P(-1 + 2f * k / n, -1), P(-1 + 2f * k / n, 1), Color.FromArgb(150, Dark), .7f); }
    }

    /// <summary>The middle line of a road, the sleepers of a railway, or the ruts of a track.</summary>
    public void Way(PointF[] points, string kind, float width)
    {
        using var path = new GraphicsPath(); path.AddCurve(points); path.Flatten(null, .3f); PointF[] p = path.PathPoints;
        var at = new List<(PointF P, float A)>(); float left = 0, step = 3 * u;
        for (int i = 1; i < p.Length; i++) { float dx = p[i].X - p[i - 1].X, dy = p[i].Y - p[i - 1].Y, size = MathF.Sqrt(dx * dx + dy * dy), a = MathF.Atan2(dy, dx); while (left < size) { at.Add((new(p[i - 1].X + dx * left / size, p[i - 1].Y + dy * left / size), a)); left += step; } left -= size; }
        if (kind == "rail")
        {
            for (int i = 0; i < at.Count; i += 4) Line(Turn(at[i].P.X, at[i].P.Y, at[i].A, 0, -width * .36f), Turn(at[i].P.X, at[i].P.Y, at[i].A, 0, width * .36f), Color.FromArgb(200, 74, 54, 40), 2.6f);
            foreach (float side in new[] { -.2f, .2f }) { using Pen rail = Nib(Dark, 2); d.DrawLines(rail, [.. at.Where((_, i) => i % 6 == 0).Select(q => Turn(q.P.X, q.P.Y, q.A, 0, width * side + Off(.5f * u)))]); }
            return;
        }
        if (kind == "track") { foreach (float side in new[] { -.25f, .25f }) Dashes(side * width, 9, 4, Color.FromArgb(150, 78, 58, 38), 2); return; }
        Dashes(0, 6, 5, Color.FromArgb(215, 236, 226, 198), 3.4f);
        void Dashes(float side, int on, int off, Color c, float w) { using Pen pen = Nib(c, w); for (int i = 0; i + on < at.Count; i += on + off) d.DrawCurve(pen, [.. new[] { 0, on / 2, on }.Select(k => Turn(at[i + k].P.X, at[i + k].P.Y, at[i + k].A, 0, side + Off(.8f * u)))]); }
    }

    Font Written(float size) => new(Font, size * u, FontStyle.Bold, GraphicsUnit.Pixel);
    public SizeF Size(string text, float size) { using Font f = Written(size); return d.MeasureString(text, f, int.MaxValue, StringFormat.GenericTypographic); }
    public void Text(string text, float x, float y, float size, Color c) { using Font f = Written(size); using var b = new SolidBrush(c); SizeF s = Size(text, size); d.DrawString(text, f, b, x - s.Width / 2, y - s.Height / 2, StringFormat.GenericTypographic); }

    /// <summary>A piece of paper with torn ends.</summary>
    public void Patch(float x, float y, float w, float h, float turn)
    {
        GraphicsState was = d.Save(); d.TranslateTransform(x, y); d.RotateTransform(turn); var p = new List<PointF>(); int nx = Math.Max(3, (int)(w / (26 * u))), ny = Math.Max(3, (int)(h / (9 * u)));
        for (int i = 0; i < nx; i++) p.Add(new(-w / 2 + w * i / nx, -h / 2 + Off(1.6f * u)));
        for (int i = 0; i < ny; i++) p.Add(new(w / 2 + Off(5 * u), -h / 2 + h * i / ny));
        for (int i = 0; i < nx; i++) p.Add(new(w / 2 - w * i / nx, h / 2 + Off(1.6f * u)));
        for (int i = 0; i < ny; i++) p.Add(new(-w / 2 + Off(5 * u), h / 2 - h * i / ny));
        PointF[] edge = [.. p]; using var shade = new SolidBrush(Color.FromArgb(90, 20, 14, 8)); d.TranslateTransform(4 * u, 5 * u); d.FillPolygon(shade, edge); d.TranslateTransform(-4 * u, -5 * u);
        using var fill = new LinearGradientBrush(new RectangleF(-w / 2 - 9 * u, -h / 2 - 9 * u, w + 18 * u, h + 18 * u), Color.FromArgb(236, 216, 174), Color.FromArgb(210, 182, 132), 35f); d.FillPolygon(fill, edge); using Pen rim = Nib(Color.FromArgb(190, 96, 66, 36), 1.5f); d.DrawPolygon(rim, edge);
        for (int k = 0; k < w * h / (260 * u * u); k++) { using var spot = new SolidBrush(Color.FromArgb(random.Next(12, 46), 92, 62, 30)); float q = random.NextSingle() * 2.6f * u; d.FillEllipse(spot, Off(w * .48f), Off(h * .44f), q, q); }
        d.Restore(was);
    }

    public void Strip(string text, float x, float y, float size, Color c, float turn, bool underline = false)
    {
        SizeF s = Size(text, size); Patch(x, y, s.Width + 22 * u, s.Height * .92f, turn);
        GraphicsState was = d.Save(); d.TranslateTransform(x, y); d.RotateTransform(turn); Text(text, 0, 0, size, c);
        if (underline) Line(new(-s.Width / 2, s.Height * .33f), new(s.Width / 2, s.Height * .33f), c, 2.2f);
        d.Restore(was);
    }

    public void Arrow(PointF[] p, Color c, float width)
    {
        using Pen pen = Nib(c, width); if (p.Length > 2) d.DrawCurve(pen, p); else d.DrawLine(pen, p[0], p[1]);
        PointF to = p[^1], from = p[^2]; float a = MathF.Atan2(to.Y - from.Y, to.X - from.X); d.DrawLines(pen, [Turn(to.X, to.Y, a + .5f, -11 * u, 0), to, Turn(to.X, to.Y, a - .5f, -11 * u, 0)]);
    }

    public void Compass(float x, float y, float r)
    {
        Round(5, Color.FromArgb(90, 20, 14, 8), 0); Round(0, Paper, 1.6f); void Round(float off, Color c, float rim) { PointF[] p = [.. Enumerable.Range(0, 40).Select(k => Turn(x + off * u, y + off * u, k * .157f, r + Off(2.4f * u), 0))]; using var b = new SolidBrush(c); d.FillClosedCurve(b, p); if (rim > 0) { using Pen pen = Nib(Color.FromArgb(120, 84, 50), rim); d.DrawClosedCurve(pen, p); } }
        using Pen thin = Nib(Dark, 1.5f); d.DrawEllipse(thin, x - r * .42f, y - r * .42f, r * .84f, r * .84f); using var ink = new SolidBrush(Dark); using var pale = new SolidBrush(Color.FromArgb(240, 224, 186));
        for (int k = 0; k < 8; k++)
        {
            int order = k < 4 ? k * 2 + 1 : (k - 4) * 2; float a = order * MathF.PI / 4 - MathF.PI / 2, tip = order % 2 == 0 ? r * .58f : r * .36f; PointF end = Turn(x, y, a, tip, 0), one = Turn(x, y, a + MathF.PI / 4, r * .11f, 0), two = Turn(x, y, a - MathF.PI / 4, r * .11f, 0);
            d.FillPolygon(ink, [new(x, y), one, end]); d.FillPolygon(pale, [new(x, y), two, end]); d.DrawPolygon(thin, [new(x, y), two, end]);
        }
        Text("N", x, y - r * .77f, 27, Dark); Text("S", x, y + r * .77f, 27, Dark); Text("E", x + r * .77f, y, 27, Dark); Text("W", x - r * .77f, y, 27, Dark);
    }

    /// <summary>A sign in ink, about 44 units wide.</summary>
    public void Icon(string kind, float x, float y, Color c)
    {
        using Pen pen = Nib(c, 3); using Pen thin = Nib(c, 2.2f); using var fill = new SolidBrush(c); using var back = new SolidBrush(Color.FromArgb(150, Paper));
        PointF P(float a, float b) => new(x + a * u, y + b * u);
        void Ring(float q) { PointF[] p = [.. Enumerable.Range(0, 16).Select(k => Turn(x, y, k * .42f, (q + Off(1.1f)) * u, 0))]; d.FillClosedCurve(back, p); d.DrawCurve(pen, p); }
        void Lines(Pen with, params PointF[] p) => d.DrawLines(with, p);
        switch (kind)
        {
            case "cross": using (Pen wide = Nib(c, 4.6f)) { d.DrawCurve(wide, [P(-14, -13), P(1, 1), P(14, 14)]); d.DrawCurve(wide, [P(13, -14), P(-1, 0), P(-13, 13)]); } break;
            case "eye": d.FillClosedCurve(back, [P(-22, 0), P(0, -13), P(22, 0), P(0, 13)]); d.DrawCurve(pen, [P(-22, 0), P(-11, -10), P(0, -13), P(11, -10), P(22, 0)]); d.DrawCurve(pen, [P(-22, 0), P(-11, 10), P(0, 13), P(11, 10), P(22, 0)]); d.DrawEllipse(thin, x - 7 * u, y - 7 * u, 14 * u, 14 * u); d.FillEllipse(fill, x - 3 * u, y - 3 * u, 6 * u, 6 * u); break;
            case "shield": Ring(22); d.DrawPolygon(thin, [P(-10, -10), P(0, -13), P(10, -10), P(9, 4), P(0, 13), P(-9, 4)]); Lines(thin, P(0, -6), P(0, 6)); Lines(thin, P(-5, -1), P(5, -1)); break;
            case "stairs": Ring(22); Lines(thin, P(-13, -9), P(-6, -9), P(-6, -3), P(1, -3), P(1, 3), P(8, 3), P(8, 9), P(14, 9)); break;
            case "door": Ring(22); Lines(thin, P(-7, 12), P(-7, -12), P(7, -12), P(7, 12), P(-7, 12)); d.FillEllipse(fill, x + 1 * u, y - 1 * u, 4 * u, 4 * u); break;
            case "car": Ring(22); Lines(thin, P(-14, 5), P(-14, -1), P(-8, -2), P(-5, -8), P(5, -8), P(9, -2), P(14, 0), P(14, 5), P(-14, 5)); d.FillEllipse(fill, x - 10 * u, y + 2 * u, 7 * u, 7 * u); d.FillEllipse(fill, x + 3 * u, y + 2 * u, 7 * u, 7 * u); break;
            case "flare": Ring(17); for (int k = 0; k < 10; k++) d.DrawLine(thin, Turn(x, y, k * .628f, 23 * u, 0), Turn(x, y, k * .628f, (30 + k % 2 * 5) * u, 0)); d.FillEllipse(fill, x - 5 * u, y - 5 * u, 10 * u, 10 * u); break;
            case "two": Ring(22); foreach (int k in new[] { -7, 7 }) { d.DrawEllipse(thin, x + (k - 4) * u, y - 11 * u, 8 * u, 8 * u); d.DrawCurve(thin, [P(k - 6, 11), P(k - 4, 1), P(k + 4, 1), P(k + 6, 11)]); } break;
            case "crate": d.FillRectangle(back, x - 14 * u, y - 14 * u, 28 * u, 28 * u); Lines(pen, P(-14, -14), P(14, -13), P(14, 14), P(-14, 13), P(-14, -14)); Lines(thin, P(-14, -14), P(14, 14)); Lines(thin, P(14, -13), P(-14, 13)); break;
            case "barrier": using (var yellow = new SolidBrush(Color.FromArgb(214, 164, 38))) d.FillRectangle(yellow, x - 22 * u, y - 8 * u, 44 * u, 16 * u); for (int k = -20; k < 18; k += 11) Lines(Nib(Dark, 4), P(k, 7), P(k + 8, -7)); Closed([P(-22, -8), P(22, -8), P(22, 8), P(-22, 8)], Dark, 2.4f); break;
            case "question": Ring(22); Text("?", x, y, 34, c); break;
            case "star": d.DrawPolygon(pen, [.. Enumerable.Range(0, 5).Select(k => Turn(x, y, k * 2 * MathF.PI * 2 / 5 - MathF.PI / 2, 20 * u, 0))]); break;
            case "skull": d.FillEllipse(back, x - 14 * u, y - 18 * u, 28 * u, 26 * u); d.DrawArc(pen, x - 14 * u, y - 18 * u, 28 * u, 27 * u, 130, 280); Lines(pen, P(-9, 6), P(-8, 15), P(8, 15), P(9, 6)); d.FillEllipse(fill, x - 9 * u, y - 7 * u, 7 * u, 8 * u); d.FillEllipse(fill, x + 2 * u, y - 7 * u, 7 * u, 8 * u); Lines(thin, P(0, 8), P(0, 15)); break;
            default: Ring(22); break;
        }
    }
}
