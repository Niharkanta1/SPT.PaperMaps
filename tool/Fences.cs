using System.Drawing;

/// <summary>Finds fences and free walls as straight runs, so that they become clean lines and litter does not.</summary>
static class Fences
{
    const int Turns = 72;
    readonly record struct Run(float X0, float Y0, float X1, float Y1, float Length);

    /// <param name="solid">Something thin was felt there.</param>
    /// <param name="line">The photo has a thin bright line there.</param>
    /// <param name="both">What was only felt does not count as a fence.</param>
    public static List<(PointF A, PointF B)> Find(int w, int h, float perMetre, bool[] solid, bool[] line, bool both)
    {
        // Cells of 0.4 m: 2 felt, 1 only seen.
        const float cell = .4f; float size = cell * perMetre; int cw = (int)(w / size) + 1, ch = (int)(h / size) + 1; var map = new byte[cw * ch];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int i = y * w + x; byte v = (byte)((solid[i] ? 2 : 0) + (line[i] ? 1 : 0)); if (v == 0) continue;
            int c = (int)(y / size) * cw + (int)(x / size); map[c] |= v;
        }

        byte At(float x, float y) { int a = (int)MathF.Round(x), b = (int)MathF.Round(y); return a < 0 || b < 0 || a >= cw || b >= ch ? (byte)0 : map[b * cw + a]; }
        // A run may be one cell beside its line.
        byte Near(float x, float y, float nx, float ny) => (byte)(At(x, y) | At(x + nx, y + ny) | At(x - nx, y - ny));

        Run Best(int seed)
        {
            float sx = seed % cw, sy = seed / cw; Run best = default;
            for (int k = 0; k < Turns; k++)
            {
                float a = k * MathF.PI / Turns, dx = MathF.Cos(a), dy = MathF.Sin(a), nx = -dy, ny = dx; int hits = 1, felt = 0, shown = 0, beside = 0, all = 1; var ends = new int[2];
                for (int side = 0; side < 2; side++)
                {
                    int sign = side == 0 ? 1 : -1, gap = 0, hits1 = 0, felt1 = 0, beside1 = 0, shown1 = 0;
                    for (int t = 1; t < 150 && gap < 9; t++)
                    {
                        float x = sx + dx * t * sign, y = sy + dy * t * sign; byte v = Near(x, y, nx, ny);
                        if (At(x + nx * 4.5f, y + ny * 4.5f) > 0) beside1++; if (At(x - nx * 4.5f, y - ny * 4.5f) > 0) beside1++;
                        if (v == 0) { gap++; continue; }
                        gap = 0; hits1++; if (v >= 2) felt1++; if (v % 2 == 1) shown1++; ends[side] = t; hits += hits1; felt += felt1; beside += beside1; shown += shown1; hits1 = felt1 = beside1 = shown1 = 0;
                    }
                }
                all += ends[0] + ends[1]; float metres = all * cell; if (metres <= best.Length) continue;
                float full = hits / (float)all, sure = felt / (float)all, busy = beside / (float)all;
                if (both && shown < .3f * all) continue;
                // Short ones have to be felt nearly everywhere; long ones may have gaps or only be seen.
                bool wall = metres >= 4 && sure > .85f && busy < .3f, fence = metres >= 11 && full > .7f && sure > .35f && busy < .18f, seen = metres >= 20 && full > .7f && busy < .14f;
                if (wall || fence || seen) best = new(sx - dx * ends[1], sy - dy * ends[1], sx + dx * ends[0], sy + dy * ends[0], metres);
            }
            return best;
        }

        int[] seeds = [.. Enumerable.Range(0, map.Length).Where(i => map[i] > 0 && (i % cw + i / cw) % 2 == 0)]; var runs = new Run[seeds.Length];
        Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => runs[i] = Best(seeds[i]));

        // The longest first; what lies along one that is already there is the same fence.
        var used = new bool[cw * ch]; var found = new List<(PointF A, PointF B)>();
        foreach (Run r in runs.Where(r => r.Length > 0).OrderByDescending(r => r.Length))
        {
            int n = Math.Max(1, (int)(r.Length / cell)), first = -1, last = -1, fresh = 0;
            for (int t = 0; t <= n; t++) { int c = Cell(t); if (used[c]) continue; if (first < 0) first = t; last = t; fresh++; }
            if (fresh * cell < 3.5f || fresh < .6f * (last - first + 1)) continue;
            PointF P(int t) => new(r.X0 + (r.X1 - r.X0) * t / n, r.Y0 + (r.Y1 - r.Y0) * t / n);
            int Cell(int t) { PointF p = P(t); return Math.Clamp((int)MathF.Round(p.Y), 0, ch - 1) * cw + Math.Clamp((int)MathF.Round(p.X), 0, cw - 1); }
            for (int t = first; t <= last; t++) { int c = Cell(t), x = c % cw, y = c / cw; for (int dy = -3; dy <= 3; dy++) for (int dx = -3; dx <= 3; dx++) if (x + dx >= 0 && y + dy >= 0 && x + dx < cw && y + dy < ch) used[(y + dy) * cw + x + dx] = true; }
            found.Add((P(first), P(last)));
        }

        // Ends close to each other meet in a corner.
        var points = found.SelectMany(f => new[] { f.A, f.B }).ToArray();
        for (int i = 0; i < points.Length; i++)
        {
            int to = -1; float least = 2.6f / cell;
            for (int k = 0; k < i; k++) { if (k / 2 == i / 2) continue; float q = MathF.Sqrt((points[k].X - points[i].X) * (points[k].X - points[i].X) + (points[k].Y - points[i].Y) * (points[k].Y - points[i].Y)); if (q < least) (least, to) = (q, k); }
            if (to >= 0) points[i] = points[to];
        }
        PointF Back(PointF p) => new((p.X + .5f) * size, (p.Y + .5f) * size);
        return [.. Enumerable.Range(0, found.Count).Select(i => (Back(points[2 * i]), Back(points[2 * i + 1])))];
    }
}
