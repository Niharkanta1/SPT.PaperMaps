using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

/// <summary>What owners of the map wrote into its margins, with different pens and hands. All floors of a map get the same.</summary>
static class Scribbles
{
    static readonly string[] Hands = [.. new[] { "Ink Free", "Segoe Script", "Bradley Hand ITC", "Segoe Print" }.Where(n => FontFamily.Families.Any(f => f.Name == n)).DefaultIfEmpty("Comic Sans MS")];
    static readonly Color[] Inks = [Color.FromArgb(235, 26, 38, 104), Color.FromArgb(235, 40, 36, 38), Color.FromArgb(235, 142, 24, 22), Color.FromArgb(205, 58, 54, 52)];

    /// <param name="lines">What to write. A line in ~ is crossed out.</param>
    public static List<RectangleF> Write(Graphics d, int w, int h, int border, string name, IReadOnlyList<string> lines)
    {
        uint seed = 5381; foreach (char c in name) seed = seed * 33 + c; var random = new Random((int)(seed & 0x7fffffff)); float u = Math.Max(w, h) / 3000f; float One() => random.NextSingle();
        d.SmoothingMode = SmoothingMode.AntiAlias; d.TextRenderingHint = TextRenderingHint.AntiAlias;
        // Six places along the four margins, each used once.
        var places = new List<(float X, float Y, float Turn, float Room)>(); float mid = border * .5f; var written = new List<RectangleF>();
        foreach (float at in new[] { .27f, .72f }) { float x = (at + One() * .08f - .04f) * w, y = (at + One() * .08f - .04f) * h; places.Add((x, mid, 0, .4f * w)); places.Add((x, h - mid, 0, .4f * w)); places.Add((mid, y, -90, .4f * h)); places.Add((w - mid, y, 90, .4f * h)); }
        var free = new Queue<(float X, float Y, float Turn, float Room)>(places.OrderBy(_ => random.Next()));
        foreach (string line in lines)
        {
            if (!free.TryDequeue(out var p)) break;
            bool off = line.StartsWith('~'); string text = line.Trim('~'); Color ink = Inks[random.Next(Inks.Length)]; float size = (29 + One() * 8) * u;
            Font font = Of(Hands[random.Next(Hands.Length)], size); SizeF s = d.MeasureString(text, font, int.MaxValue, StringFormat.GenericTypographic);
            if (s.Width > p.Room) { float less = size * p.Room / s.Width; font.Dispose(); font = Of(font.Name, less); s = d.MeasureString(text, font, int.MaxValue, StringFormat.GenericTypographic); }
            GraphicsState was = d.Save(); d.TranslateTransform(p.X, p.Y); d.RotateTransform(p.Turn + One() * 2.4f - 1.2f);
            using (var brush = new SolidBrush(ink)) d.DrawString(text, font, brush, -s.Width / 2, -s.Height / 2, StringFormat.GenericTypographic);
            using (var pen = new Pen(ink, 2.2f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                PointF[] Stroke(float y, float rise) => [.. Enumerable.Range(0, 7).Select(k => new PointF(-s.Width * .53f + s.Width * 1.06f * k / 6, y + rise * k / 6 + (One() * 4 - 2) * u))];
                if (off) { d.DrawCurve(pen, Stroke(2 * u, -3 * u)); d.DrawCurve(pen, Stroke(-3 * u, 5 * u)); }
                else if (One() < .35f) d.DrawCurve(pen, Stroke(s.Height * .44f, 0));
            }
            d.Restore(was); font.Dispose(); written.Add(p.Turn == 0 ? new(p.X - s.Width / 2, p.Y - s.Height / 2, s.Width, s.Height) : new(p.X - s.Height / 2, p.Y - s.Width / 2, s.Height, s.Width));
        }

        // Somebody counted something, and somebody tried whether a pen still writes.
        if (free.TryDequeue(out var t)) At(t, pen =>
        {
            int all = random.Next(6, 19), group = (all - 1) / 5 + 1; float left = -group * 24 * u;
            for (int k = 0; k < all; k++) { float x = left + (k / 5 * 48 + k % 5 * 8) * u; if (k % 5 == 4) d.DrawLine(pen, x - 38 * u, 11 * u, x - 2 * u, -12 * u); else d.DrawLine(pen, x + (One() * 3 - 1) * u, -14 * u, x + (One() * 3 - 1) * u, 14 * u); }
        });
        if (free.TryDequeue(out var l) && One() < .7f) At(l, pen => d.DrawCurve(pen, [.. Enumerable.Range(0, 46).Select(k => new PointF((k * 2.6f - 60 + 11 * MathF.Cos(k * .95f)) * u, (13 + One() * 3) * MathF.Sin(k * .95f) * u))]));

        return written;

        void At((float X, float Y, float Turn, float Room) p, Action<Pen> draw) { GraphicsState was = d.Save(); d.TranslateTransform(p.X, p.Y); d.RotateTransform(p.Turn + One() * 6 - 3); using (var pen = new Pen(Inks[random.Next(Inks.Length)], 2.4f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round }) draw(pen); d.Restore(was); }
        Font Of(string hand, float size) => new(hand, size, hand == "Ink Free" ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }
}
