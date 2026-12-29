/// <summary>
/// Finds the ground of a map with hills. No photo shows it, because each one is cut at one height. The ground is what stays when
/// everything narrow and steep is taken off, in steps from small to large, so that a hill stays and a house does not.
/// </summary>
static class Hills
{
    const float Widest = 75, Slope = .32f, Steps = 3.2f, Unknown = -1000;

    /// <param name="h">Metres, or below -15 where nothing was measured.</param>
    /// <returns>Metres of the ground in every cell, and where something with an even top, a building, stands on it.</returns>
    public static (float[] Ground, bool[] Built, bool[] Rough) Find(float[] h, Func<int, bool> plant, int w, int tall, float cell)
    {
        var g = new Grid(w, tall); float[] now = g.Numbers(i => h[i] < -15 ? Unknown : h[i]); int last = 0; bool[] stands = new bool[g.N];
        for (float metres = 1.2f; metres < Widest; metres *= 1.7f)
        {
            int r = Math.Max(1, (int)(metres / cell / 2)); float most = Math.Min(Slope * (r - last) * cell * 2 + .9f, Steps); last = r;
            float[] open = Slide(Slide(now, w, tall, r, false), w, tall, r, true), before = now;
            now = g.Numbers(i => before[i] == Unknown ? Unknown : before[i] - open[i] > most ? open[i] : before[i]);
            for (int i = 0; i < g.N; i++) stands[i] |= before[i] != Unknown && before[i] - open[i] > most;
        }

        // Rocks are rough, roofs are even.
        int d = Math.Max(1, (int)MathF.Round(1.8f / cell));
        bool[] even = g.Mask(i => { int x = i % w, y = i / w; return x >= d && y >= d && x < w - d && y < tall - d && Bend(i, d) < .22f && Bend(i, d * w) < .22f; });
        float Bend(int i, int o) => Math.Abs(h[i - o] + h[i + o] - 2 * h[i]);
        bool[] built = g.Mask(i => stands[i] && h[i] - now[i] > 1.8f);
        float[] ground = now;
        foreach (List<int> part in g.Parts(built))
        {
            float share = part.Count(i => even[i]) / (float)part.Count, area = part.Count * cell * cell;
            // Most of a flat roof lies at one height, whatever stands on it. A hill under grass is no roof.
            float flat = part.GroupBy(i => (int)(h[i] / .5f)).OrderBy(b => b.Key).Select(b => (b.Key, Count: b.Count())).ToList() is var bins ? bins.Max(b => b.Count + bins.Where(o => o.Key == b.Key + 1).Sum(o => o.Count)) / (float)part.Count : 0;
            if (area > 12 && part.Count(plant) < part.Count * .4f && (share > (area > 400 ? .5f : .34f) || flat > .45f)) continue;
            foreach (int i in part) built[i] = false;
        }

        // Cliffs and boulders: uneven, and steep or high above the ground.
        float[] much = g.Blur(g.Numbers(i => h[i] > -15 && !even[i] ? 1 : 0), Math.Max(1, (int)(2 / cell))), soft = g.Blur(g.Numbers(i => Math.Max(ground[i], -15)), Math.Max(1, (int)(2 / cell)));
        int f = (int)(4 / cell);
        bool[] rough = g.Mask(i =>
        {
            int x = i % w, y = i / w; if (built[i] || much[i] < .45f || x < f || y < f || x >= w - f || y >= tall - f) return false;
            float dx = (soft[i + f] - soft[i - f]) / (2 * f * cell), dy = (soft[i + f * w] - soft[i - f * w]) / (2 * f * cell); return dx * dx + dy * dy > .16f || h[i] - ground[i] > 1.5f;
        });
        return (ground, built, rough);
    }

    /// <summary>The least or most of a square around each cell; cells without a height say nothing.</summary>
    static float[] Slide(float[] s, int w, int tall, int r, bool most)
    {
        var a = new float[s.Length]; var b = new float[s.Length];
        Parallel.For(0, tall, y => Line(s, a, y * w, 1, w)); Parallel.For(0, w, x => Line(a, b, x, w, tall));
        return b;
        void Line(float[] from, float[] to, int start, int step, int count)
        {
            var queue = new int[count]; int head = 0, tail = 0;
            for (int i = 0; i < count + r; i++)
            {
                if (i < count && from[start + i * step] is var v && v != Unknown) { while (tail > head && (most ? from[start + queue[tail - 1] * step] <= v : from[start + queue[tail - 1] * step] >= v)) tail--; queue[tail++] = i; }
                while (tail > head && queue[head] < i - 2 * r) head++;
                if (i >= r) to[start + (i - r) * step] = tail > head ? from[start + queue[head] * step] : Unknown;
            }
        }
    }
}
