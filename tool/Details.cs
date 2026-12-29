using System.Drawing;

/// <summary>
/// What stands outside and is no building: fences, walls, containers, tents, tanks. Found from what Outrider felt for at the height
/// of a chest, from what rises above the ground, and from lines in the photo.
/// </summary>
sealed class Details
{
    /// <summary>Solid things, with outline and colour of the photo.</summary>
    public readonly List<(PointF[] Outline, Color Colour)> Bodies = [];
    /// <summary>Fences and free walls.</summary>
    public readonly List<(PointF A, PointF B)> Fence;
    /// <summary>Posts along the fences, with their direction.</summary>
    public readonly List<(float X, float Y, float Turn)> Posts = [];
    /// <summary>0 to 1: ink for edges in the photo, without litter.</summary>
    public readonly float[] Lines;

    /// <param name="solid">Something is in the way there.</param>
    /// <param name="free">Neither building nor room nor plant.</param>
    /// <param name="open">Not beside a building, where a line would only be its wall again.</param>
    /// <param name="leaf">Pixels that are leaves or grass themselves.</param>
    /// <param name="hills">Slopes and bushes feel like walls, so a fence has to show in the photo too.</param>
    /// <param name="paved">Thin lines here are more likely paint than fences.</param>
    /// <param name="soft">Plants, where lines of the photo are only leaves.</param>
    public Details(Grid g, float perMetre, bool[] solid, bool[] free, bool[] open, bool[] soft, bool[] leaf, bool[] paved, float[] light, Func<List<int>, Color> colour, bool hills)
    {
        float m = perMetre, m2 = m * m; int one = Math.Max(1, (int)(.3f * m));
        // Bodies are thicker than a fence.
        bool[] mask = g.Mask(i => solid[i] && free[i]);
        float[] inside = g.Inside(mask); bool[] core = g.Mask(i => inside[i] > .62f * m); float[] fromCore = g.Inside(g.Mask(i => !core[i]));
        bool[] body = g.Mask(i => mask[i] && (core[i] || fromCore[i] < .75f * m));
        foreach (List<int> part in g.Parts(body))
        {
            // Grass on top means a bump of the ground.
            if (part.Count < 3 * m2 || part.Count(i => leaf[i]) > part.Count * .45f) { foreach (int i in part) body[i] = false; continue; }
            if (part.Count > 2500 * m2) continue;
            var own = new HashSet<int>(part); int x0 = part.Min(i => i % g.W) - 1, y0 = part.Min(i => i / g.W) - 1, w = part.Max(i => i % g.W) - x0 + 2, h = part.Max(i => i / g.W) - y0 + 2;
            var small = new bool[w * h]; foreach (int i in part) small[(i / g.W - y0) * w + i % g.W - x0] = true;
            Color c = colour(part);
            foreach (PointF[] o in Outline.Of(small, w, h).Where(o => o.Length > 3 * m).OrderByDescending(o => o.Length).Take(1))
            {
                PointF[] line = Box(part, g.W, m) ?? Outline.Simplify([.. o.Select(p => new PointF(p.X + x0, p.Y + y0))], .7f * m); if (line.Length > 2) Bodies.Add((line, c));
            }
        }

        // Edges in the photo: the dark side of each step in brightness.
        float[] fine = g.Blur(light, Math.Max(1, (int)(.4f * m))), around = g.Blur(light, Math.Max(2, (int)(1.1f * m)));
        bool[] dark = g.Mask(i => !soft[i] && fine[i] < around[i] - .045f);
        Lines = new float[g.N];
        foreach (List<int> part in g.Parts(dark))
        {
            // Litter is short; what people build is long and thin.
            int extent = Extent(part, g.W); if (extent < 4.5f * m || part.Count > extent * extent * .55f) continue;
            foreach (int i in part) Lines[i] = Math.Clamp((around[i] - fine[i] - .03f) * 7, 0, .75f);
        }

        // Fences: thin parts of what is solid, and thin bright lines of the photo. Lines in the middle of a yard are paint, at its edge they may be a fence.
        float[] yard = g.Inside(paved);
        // Kerbs are brighter than one side only, and what lies along a building or a container belongs to that.
        float[] sharp = g.Blur(light, Math.Max(1, (int)(.15f * m)), 1), clear = g.Inside(g.Mask(i => !body[i])); int away = Math.Max(2, (int)(1.1f * m));
        bool Thin(int i)
        {
            int x = i % g.W, y = i / g.W; if (x < away || y < away || x >= g.W - away || y >= g.H - away) return false; int slant = Math.Max(1, (int)(away * .7f));
            foreach (int d in new[] { away, away * g.W, slant * (g.W + 1), slant * (g.W - 1) }) if (sharp[i] > sharp[i - d] + .06f && sharp[i] > sharp[i + d] + .06f) return true;
            return false;
        }
        Fence = Fences.Find(g.W, g.H, m, g.Mask(i => free[i] && open[i] && clear[i] > .8f * m && solid[i]), g.Mask(i => free[i] && open[i] && clear[i] > .8f * m && !leaf[i] && yard[i] < 2.5f * m && Thin(i)), hills);
        foreach ((PointF from, PointF to) in Fence)
        {
            float dx = to.X - from.X, dy = to.Y - from.Y, size = MathF.Sqrt(dx * dx + dy * dy); if (size < 10 * m) continue;
            int n = (int)MathF.Round(size / (5 * m)); for (int k = 0; k <= n; k++) Posts.Add((from.X + dx * k / n, from.Y + dy * k / n, MathF.Atan2(dy, dx)));
        }
    }

    /// <summary>Most of what people put somewhere is a box; its measured outline is only as fine as the raster.</summary>
    /// <returns>Null when the part has another shape.</returns>
    static PointF[]? Box(List<int> part, int w, float m) => Around(part, w) is var (box, full) && full > .7f ? box : null;

    static (PointF[] Box, float Full) Around(List<int> part, int w)
    {
        PointF[] best = []; float least = float.MaxValue;
        for (int k = 0; k < 36; k++)
        {
            float a = k * MathF.PI / 72, c = MathF.Cos(a), s = MathF.Sin(a), a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
            foreach (int i in part) { float x = i % w, y = i / w, p = x * c + y * s, q = y * c - x * s; a0 = Math.Min(a0, p); a1 = Math.Max(a1, p); b0 = Math.Min(b0, q); b1 = Math.Max(b1, q); }
            float size = (a1 - a0 + 1) * (b1 - b0 + 1); if (size >= least) continue;
            least = size; best = [P(a0, b0), P(a1, b0), P(a1, b1), P(a0, b1)]; PointF P(float p, float q) => new(p * c - q * s, p * s + q * c);
        }
        return (best, part.Count / least);
    }

    static int Extent(List<int> part, int w)
    {
        int x0 = int.MaxValue, x1 = 0, y0 = int.MaxValue, y1 = 0; foreach (int i in part) { int x = i % w, y = i / w; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return (int)MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) + 1;
    }
}
