using System.Drawing;

/// <summary>Turns masks into outlines that a pen can follow.</summary>
static class Outline
{
    static readonly (int X, int Y)[] Steps = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    /// <summary>All outlines along the sides of the pixels, holes included.</summary>
    public static List<PointF[]> Of(bool[] m, int w, int h)
    {
        bool In(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && m[y * w + x];
        // Direction d from corner (x, y) is an edge if the pixel on its right is inside and the one on its left is not.
        bool Edge(int x, int y, int d) => d switch { 0 => In(x, y) && !In(x, y - 1), 1 => In(x - 1, y) && !In(x, y), 2 => In(x - 1, y - 1) && !In(x - 1, y), _ => In(x, y - 1) && !In(x - 1, y - 1) };
        var done = new HashSet<long>(); var all = new List<PointF[]>();
        for (int y = 0; y <= h; y++) for (int x = 0; x <= w; x++)
        {
            if (!Edge(x, y, 0) || !done.Add(Key(x, y, 0))) continue;
            var line = new List<PointF> { new(x, y) }; int cx = x + 1, cy = y, d = 0;
            while (cx != x || cy != y || line.Count < 3)
            {
                line.Add(new(cx, cy));
                int next = (d + 1) % 4; if (!Edge(cx, cy, next)) { next = d; if (!Edge(cx, cy, next)) next = (d + 3) % 4; }
                if (!Edge(cx, cy, next) || !done.Add(Key(cx, cy, next))) break;
                d = next; cx += Steps[d].X; cy += Steps[d].Y;
            }
            all.Add([.. line]);
        }
        return all;
        long Key(int x, int y, int d) => ((long)y * (w + 1) + x) * 4 + d;
    }

    /// <summary>Leaves out every point that lies closer than this to the straight line between its neighbours.</summary>
    public static PointF[] Simplify(PointF[] p, float near)
    {
        if (p.Length < 4) return p;
        int far = 0; float most = 0;
        for (int i = 1; i < p.Length; i++) { float q = MathF.Pow(p[i].X - p[0].X, 2) + MathF.Pow(p[i].Y - p[0].Y, 2); if (q > most) (most, far) = (q, i); }
        var keep = new bool[p.Length]; keep[0] = keep[far] = true;
        var open = new Stack<(int, int)>(); open.Push((0, far)); open.Push((far, p.Length));
        while (open.Count > 0)
        {
            (int a, int b) = open.Pop(); PointF s = p[a], e = p[b % p.Length]; float dx = e.X - s.X, dy = e.Y - s.Y, size = MathF.Sqrt(dx * dx + dy * dy), worst = near; int at = -1;
            for (int i = a + 1; i < b; i++) { float q = size < .01f ? MathF.Sqrt(MathF.Pow(p[i].X - s.X, 2) + MathF.Pow(p[i].Y - s.Y, 2)) : Math.Abs((p[i].X - s.X) * dy - (p[i].Y - s.Y) * dx) / size; if (q > worst) (worst, at) = (q, i); }
            if (at < 0) continue;
            keep[at] = true; open.Push((a, at)); open.Push((at, b));
        }
        return [.. p.Where((_, i) => keep[i])];
    }
}
