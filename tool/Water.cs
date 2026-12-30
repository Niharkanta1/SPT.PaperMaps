using System.IO.Compression;
using System.Text.Json.Nodes;

/// <summary>
/// Lakes and ponds from the scan. The game's water is often a plain rectangle under the ground. Where the ground was measured, the
/// scan already kept only what lies above it. Elsewhere the basin in the photo decides: the water fills it from the middle to its rim.
/// </summary>
sealed class Water
{
    /// <summary>Square metres. Older scans hold every puddle too.</summary>
    private const double Least = 400;
    private readonly float[] _wet;
    private readonly int _wide, _high;

    /// <summary>Height of the lowest surface, in metres of the game.</summary>
    public double Height { get; private set; } = double.MaxValue;

    /// <summary>Filled up to a level, so nothing in it rises above the water.</summary>
    public bool Filled { get; private init; }

    /// <summary>Usual brightness of the bottom in the photo.</summary>
    public double Bottom { get; private set; } = .4;

    private Water(float[] wet, int wide, int high) { _wet = wet; _wide = wide; _high = high; }

    /// <param name="light">Brightness of the photo from outside, one number for each pixel.</param>
    /// <returns>Null where there is no water.</returns>
    public static Water? Find(string photos, JsonNode info, double[] light, int W, int H)
    {
        // Yards with puddles can look like ponds. A person who knows the map says so in its file.
        string about = Path.Combine("maps", Path.GetFileName(photos) + ".json");
        if (File.Exists(about) && JsonNode.Parse(File.ReadAllText(about))?["dry"] is { } dry && (bool)dry) return null;

        Water? lakes = Lakes(photos, info, about, W, H);
        if (lakes is not null) return lakes;
        if ((string?)info["water"] is not { } file || !File.Exists(Path.Combine(photos, file))) return null;
        int wide = (int)info["heightsWide"]!, high = (int)info["heightsHigh"]!; double size = (double)info["heightCell"]!;
        ushort[] water = Read(Path.Combine(photos, file)), ground = Read(Path.Combine(photos, "outside.heights.gz"));
        var seen = new bool[water.Length]; var wet = new bool[W * H]; var found = new Water(new float[W * H], W, H); bool any = false;
        for (int s = 0; s < water.Length; s++)
        {
            if (water[s] == 0 || seen[s]) continue;
            var part = new List<int> { s }; seen[s] = true;
            for (int n = 0; n < part.Count; n++)
            {
                int c = part[n], x = c % wide, y = c / wide;
                foreach ((int a, int b) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                    if (a >= 0 && b >= 0 && a < wide && b < high && water[b * wide + a] == water[s] && !seen[b * wide + a]) { seen[b * wide + a] = true; part.Add(b * wide + a); }
            }

            if (part.Count * size * size < Least) continue;
            var may = new HashSet<int>(part); bool known = part.Count(c => ground[c] != 0) > part.Count / 2;
            bool In(int x, int y) => may.Contains(Math.Min(high - 1, y * high / H) * wide + Math.Min(wide - 1, x * wide / W));
            if (known)
            {
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (In(x, y)) wet[y * W + x] = true;
            }
            else
            {
                int mx = (int)(part.Average(c => c % wide) * W / wide), my = (int)(part.Average(c => c / wide) * H / high);
                var near = new List<double>(); for (int y = my - 12; y <= my + 12; y++) for (int x = mx - 12; x <= mx + 12; x++) near.Add(light[Math.Clamp(y, 0, H - 1) * W + Math.Clamp(x, 0, W - 1)]);
                near.Sort(); double usual = found.Bottom = near[near.Count / 2]; int first = my * W + mx;
                var basin = new HashSet<int> { first }; var next = new Queue<int>([first]);
                while (next.TryDequeue(out int p))
                {
                    int x = p % W, y = p / W;
                    foreach ((int a, int b) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                        if (a >= 0 && b >= 0 && a < W && b < H && In(a, b) && Math.Abs(light[b * W + a] - usual) < usual * .28 && basin.Add(b * W + a)) next.Enqueue(b * W + a);
                }

                foreach (int p in basin) wet[p] = true;
                Console.WriteLine($"Water: {basin.Count * Math.Pow(size * wide / W, 2):0} of {part.Count * size * size:0} square metres fill a basin.");
            }

            any = true; found.Height = Math.Min(found.Height, (double)info["heightsFrom"]! + (water[s] - 1) * (double)info["heightStep"]!);
        }

        if (!any) return null;
        // Plants at the shore leave holes: grow by some pixels, then shrink by one less.
        wet = Grow(Grow(wet, W, H, 5, true), W, H, 4, false);
        for (int y = 1; y < H - 1; y++) for (int x = 1; x < W - 1; x++)
        {
            int sum = 0; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) if (wet[(y + b) * W + x + a]) sum++;
            found._wet[y * W + x] = sum / 9f;
        }

        return found;
    }

    /// <summary>
    /// Fills basins from a place in each: up to the height at which the most bare bottom and the fewest plants lie under water.
    /// Water that the scan did find counts too.
    /// </summary>
    private static Water? Lakes(string photos, JsonNode info, string about, int W, int H)
    {
        if (!File.Exists(about) || JsonNode.Parse(File.ReadAllText(about)) is not { } own) return null;
        JsonArray lakes = own["lakes"] as JsonArray ?? [], rivers = own["rivers"] as JsonArray ?? [];
        // Curved water has no single height, and puddles count as water in older scans.
        bool useScan = own["scanWater"] is not { } scan || (bool)scan;
        if (lakes.Count + rivers.Count == 0) return null;
        int wide = (int)info["heightsWide"]!, high = (int)info["heightsHigh"]!; double cell = (double)info["heightCell"]!, step = (double)info["heightStep"]!, from = (double)info["heightsFrom"]!;
        ushort[] ground = Read(Path.Combine(photos, "outside.heights.gz")); ushort[] water = (string?)info["water"] is { } file ? Read(Path.Combine(photos, file)) : new ushort[ground.Length];
        using var photo = new System.Drawing.Bitmap(Straight.Of(photos, "outside.jpg")); using var small = new System.Drawing.Bitmap(photo, wide, high);
        var plant = new bool[ground.Length]; var light = new double[ground.Length];
        System.Drawing.Imaging.BitmapData data = small.LockBits(new(0, 0, wide, high), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        var px = new byte[data.Stride * high]; System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length); small.UnlockBits(data);
        for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++) { int i = y * data.Stride + x * 3; double b = px[i], g = px[i + 1], r = px[i + 2]; light[y * wide + x] = (.11 * b + .59 * g + .3 * r) / 255; plant[y * wide + x] = Scan.IsPlant(r, g, b); }
        var all = new bool[ground.Length]; var found = new Water(new float[W * H], W, H) { Filled = true }; var bottoms = new List<double>();
        for (int i = 0; i < all.Length; i++) if (water[i] != 0 && ground[i] != 0 && useScan) all[i] = true;
        foreach (JsonNode? lake in lakes)
        {
            int sx = (int)(((double)lake![0]! - (double)info["minX"]!) / cell), sy = high - 1 - (int)(((double)lake[1]! - (double)info["minZ"]!) / cell), s = sy * wide + sx;
            double top = lake.AsArray().Count > 2 ? (double)lake[2]! : double.NaN; int first = ground[s] == 0 ? ground.Where(v => v != 0).Min() : ground[s];
            // A fourth number: the water ends where nothing was measured, and so many metres from its place.
            bool inland = lake.AsArray().Count > 3; double reach = inland ? (double)lake[3]! / cell : double.MaxValue;
            int last = double.IsNaN(top) ? first + (int)(9 / step) : (int)((top - from) / step) + 1;
            var seen = new bool[ground.Length]; var open = new PriorityQueue<int, int>(); open.Enqueue(s, first); seen[s] = true; var order = new List<int>(); double score = 0, best = 0; int count = 0, level = first, at = first;
            while (open.TryDequeue(out int c, out int h))
            {
                if (h > last) break;
                if (h > level) { if (score > best) { best = score; count = order.Count; at = level; } level = h; }
                order.Add(c); score += plant[c] ? -1.5 : 1; int x = c % wide, y = c / wide;
                foreach ((int a, int b) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                    if (a >= 0 && b >= 0 && a < wide && b < high && !seen[b * wide + a] && !(inland && (ground[b * wide + a] == 0 || Math.Abs(a - sx) > reach || Math.Abs(b - sy) > reach))) { seen[b * wide + a] = true; open.Enqueue(b * wide + a, ground[b * wide + a] == 0 ? level : ground[b * wide + a]); }
            }

            if (!double.IsNaN(top) || score > best) { count = order.Count; at = level; }
            for (int k = 0; k < count; k++) all[order[k]] = true;
            if (count > 0) { var some = order.Take(count).Select(c => light[c]).Order().ToList(); bottoms.Add(some[some.Count / 2]); }
            double metres = from + (at - 1) * step; found.Height = Math.Min(found.Height, metres);
            Console.WriteLine($"Lake at {lake[0]}, {lake[1]}: {count * cell * cell:0} square metres up to {metres:0.0} m.");
        }

        foreach (JsonNode? river in rivers)
        {
            List<int> wet = River([.. river!.AsArray().Select(p => p!.AsArray().Select(v => (double)v!).ToArray())]);
            foreach (int c in wet) all[c] = true;
            var some = wet.Where(c => ground[c] != 0).Select(c => light[c]).Order().ToList(); if (some.Count > 0) bottoms.Add(some[some.Count / 2]);
            Console.WriteLine($"River: {wet.Count * cell * cell:0} square metres.");
        }

        if (bottoms.Count > 0) found.Bottom = bottoms.Average();
        all = Grow(Grow(all, wide, high, 3, true), wide, high, 3, false);
        // A scrap at the edge of the map is only a hole in the measurements.
        var known = new bool[all.Length];
        for (int s = 0; s < all.Length; s++)
        {
            if (!all[s] || known[s]) continue;
            var part = new List<int> { s }; known[s] = true; bool edge = false;
            for (int n = 0; n < part.Count; n++)
            {
                int x = part[n] % wide, y = part[n] / wide; edge |= x == 0 || y == 0 || x == wide - 1 || y == high - 1;
                foreach ((int a, int b) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                    if (a >= 0 && b >= 0 && a < wide && b < high && all[b * wide + a] && !known[b * wide + a]) { known[b * wide + a] = true; part.Add(b * wide + a); }
            }

            if (edge && part.Count * cell * cell < 400) foreach (int c in part) all[c] = false;
        }

        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            double sum = 0; for (int k = 0; k < 9; k++) { int cx = Math.Clamp((int)((x + (k % 3 + .5) / 3) * wide / W), 0, wide - 1), cy = Math.Clamp((int)((y + (k / 3 + .5) / 3) * high / H), 0, high - 1); if (all[cy * wide + cx]) sum++; }
            found._wet[y * W + x] = (float)(sum / 9);
        }

        return found;

        // A river falls on its way: x, z, height of the surface and the most metres to each side, for some places along it. Where nothing
        // was measured, it is as wide as that says.
        List<int> River(double[][] line)
        {
            var may = new bool[ground.Length]; var wet = new List<int>();
            for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++)
            {
                double px = (double)info["minX"]! + (x + .5) * cell, pz = (double)info["minZ"]! + (high - 1 - y + .5) * cell, near = double.MaxValue, level = 0, side = 0;
                for (int k = 1; k < line.Length; k++)
                {
                    double[] p = line[k - 1], q = line[k]; double dx = q[0] - p[0], dz = q[1] - p[1], t = Math.Clamp(((px - p[0]) * dx + (pz - p[1]) * dz) / (dx * dx + dz * dz), 0, 1);
                    double off = Math.Sqrt(Math.Pow(px - p[0] - t * dx, 2) + Math.Pow(pz - p[1] - t * dz, 2));
                    if (off < near) { near = off; level = p[2] + t * (q[2] - p[2]); side = p[3] + t * (q[3] - p[3]); }
                }

                ushort v = ground[y * wide + x];
                may[y * wide + x] = near < side && (v == 0 || from + (v - 1) * step < level);
            }

            // Single holes beside the river stay dry.
            var seen = new bool[may.Length];
            for (int s = 0; s < may.Length; s++)
            {
                if (!may[s] || seen[s]) continue;
                var part = new List<int> { s }; seen[s] = true;
                for (int n = 0; n < part.Count; n++)
                {
                    int x = part[n] % wide, y = part[n] / wide;
                    foreach ((int a, int b) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                        if (a >= 0 && b >= 0 && a < wide && b < high && may[b * wide + a] && !seen[b * wide + a]) { seen[b * wide + a] = true; part.Add(b * wide + a); }
                }

                if (part.Count * cell * cell >= 60) wet.AddRange(part);
            }

            foreach (double[] p in line) found.Height = Math.Min(found.Height, p[2]);
            return wet;
        }
    }

    /// <summary>How much of a place is water, 0 to 1. Both numbers are shares of the photo, from its top left.</summary>
    public double At(double x, double y)
    {
        double px = x * _wide - .5, py = y * _high - .5; int ix = (int)Math.Floor(px), iy = (int)Math.Floor(py);
        if (ix < 0 || iy < 0 || ix >= _wide - 1 || iy >= _high - 1) return 0;
        double fx = px - ix, fy = py - iy; int i = iy * _wide + ix;
        return (_wet[i] * (1 - fx) + _wet[i + 1] * fx) * (1 - fy) + (_wet[i + _wide] * (1 - fx) + _wet[i + _wide + 1] * fx) * fy;
    }

    private static bool[] Grow(bool[] from, int W, int H, int by, bool more)
    {
        var to = (bool[])from.Clone();
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            if (from[y * W + x] != more) continue;
            for (int b = -by; b <= by; b++) for (int a = -by; a <= by; a++)
                if (a * a + b * b <= by * by && x + a >= 0 && x + a < W && y + b >= 0 && y + b < H) to[(y + b) * W + x + a] = more;
        }

        return to;
    }

    private static ushort[] Read(string file)
    {
        using var from = new GZipStream(File.OpenRead(file), CompressionMode.Decompress); using var into = new MemoryStream(); from.CopyTo(into);
        var values = new ushort[into.Length / 2]; Buffer.BlockCopy(into.GetBuffer(), 0, values, 0, values.Length * 2); return values;
    }
}
