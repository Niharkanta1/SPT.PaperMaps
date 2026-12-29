/// <summary>Numbers for each pixel, and what the drawing needs to do with them.</summary>
sealed class Grid(int w, int h)
{
    public int W => w;
    public int H => h;
    public int N => w * h;

    public float[] Blur(float[] s, int r, int times = 2)
    {
        for (int t = 0; t < times; t++)
        {
            var a = new float[N]; var b = new float[N]; float[] from = s;
            Parallel.For(0, h, y => Line(from, a, y * w, 1, w, r));
            Parallel.For(0, w, x => Line(a, b, x, w, h, r));
            s = b;
        }
        return s;
    }

    static void Line(float[] s, float[] to, int start, int step, int count, int r)
    {
        float sum = 0; int n = 0;
        for (int i = -r; i < count; i++)
        {
            if (i + r < count) { sum += s[start + (i + r) * step]; n++; }
            if (i - r - 1 >= 0) { sum -= s[start + (i - r - 1) * step]; n--; }
            if (i >= 0) to[start + i * step] = sum / n;
        }
    }

    public bool[] Mask(Func<int, bool> test) { var m = new bool[N]; Parallel.For(0, h, y => { for (int i = y * w; i < (y + 1) * w; i++) m[i] = test(i); }); return m; }

    public float[] Numbers(Func<int, float> f) { var m = new float[N]; Parallel.For(0, h, y => { for (int i = y * w; i < (y + 1) * w; i++) m[i] = f(i); }); return m; }

    /// <summary>Rounds off a mask, then drops small blots and fills small holes.</summary>
    public bool[] Smooth(bool[] m, int r, int blot, int hole)
    {
        float[] soft = Blur(Numbers(i => m[i] ? 1 : 0), r);
        m = Mask(i => soft[i] > .5f);
        foreach (List<int> part in Parts(m)) if (part.Count < blot) foreach (int p in part) m[p] = false;
        bool[] not = Mask(i => !m[i]);
        foreach (List<int> part in Parts(not)) if (part.Count < hole) foreach (int p in part) m[p] = true;
        return m;
    }

    /// <summary>The connected parts of a mask.</summary>
    public List<List<int>> Parts(bool[] m)
    {
        var all = new List<List<int>>(); var seen = new bool[N]; var open = new Stack<int>();
        for (int s = 0; s < N; s++)
        {
            if (seen[s] || !m[s]) continue;
            var part = new List<int>(); open.Push(s); seen[s] = true;
            while (open.Count > 0)
            {
                int p = open.Pop(), x = p % w; part.Add(p);
                if (x > 0) Try(p - 1);
                if (x < w - 1) Try(p + 1);
                if (p >= w) Try(p - w);
                if (p < N - w) Try(p + w);
            }
            all.Add(part);
        }
        return all;
        void Try(int q) { if (!seen[q] && m[q]) { seen[q] = true; open.Push(q); } }
    }

    /// <summary>Distance of each pixel of the mask to its edge.</summary>
    public float[] Inside(bool[] m)
    {
        var d = new float[N];
        for (int i = 0; i < N; i++) d[i] = !m[i] ? 0 : i % w is 0 || i % w == w - 1 || i < w || i >= N - w ? 1 : 1e6f;
        for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) { int i = y * w + x; d[i] = Math.Min(d[i], Math.Min(Math.Min(d[i - 1], d[i - w]) + 1, Math.Min(d[i - w - 1], d[i - w + 1]) + 1.414f)); }
        for (int y = h - 2; y > 0; y--) for (int x = w - 2; x > 0; x--) { int i = y * w + x; d[i] = Math.Min(d[i], Math.Min(Math.Min(d[i + 1], d[i + w]) + 1, Math.Min(d[i + w + 1], d[i + w - 1]) + 1.414f)); }
        return d;
    }

    /// <summary>Clouds with a mean of 0 and a spread of 1.</summary>
    public float[] Noise(Random random, int r)
    {
        float[] n = Numbers(_ => 0); for (int i = 0; i < N; i++) n[i] = (float)random.NextDouble();
        n = Blur(n, r); float mean = n.Average(), spread = MathF.Sqrt(n.Average(v => (v - mean) * (v - mean)));
        return Numbers(i => (n[i] - mean) / spread);
    }
}
