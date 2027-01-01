using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>
/// Realistic maps: the photos themselves, evened out and small. Bright floors get darker, dark ground lighter, and measured walls are
/// drawn in, because walls that are cut open look hollow from above. Needs the plans of output/model, so draw the paper map first.
/// </summary>
static class Scan
{
    public static void Make(string map, int longest)
    {
        string photos = Path.Combine("photos", map), model = Path.Combine("output", "model", map), to = Directory.CreateDirectory(Path.Combine("output", "scan", map)).FullName;
        JsonNode info = JsonNode.Parse(File.ReadAllText(Path.Combine(photos, "map.json")))!, plan = JsonNode.Parse(File.ReadAllText(Path.Combine(model, "model.json")))!;
        int planWide = (int)plan["planWide"]!, planHigh = (int)plan["planHigh"]!;
        double minZ = (double)info["minZ"]!, high = (double)info["height"]!, wide = (double)info["width"]!, cell = (double)plan["planCell"]!;
        Water? water = null; bool looked = false, keep0 = JsonNode.Parse(File.ReadAllText(Path.Combine("maps", map + ".json")))?["keepColours"] is { } kept && (bool)kept;
        long all = 0; var images = new JsonArray();
        foreach (JsonNode? image in info["images"]!.AsArray())
        {
            string file = (string)image!["file"]!, bare = Path.GetFileNameWithoutExtension(file), planFile = Path.Combine(model, bare + ".plan.gz");
            bool inside = image["floor"] is not null;
            if (inside && !File.Exists(planFile)) continue;
            using var photo = new Bitmap(Straight.Of(photos, file));
            double scale = Math.Min(1, longest / (double)Math.Max(photo.Width, photo.Height)); int W = (int)(photo.Width * scale), H = (int)(photo.Height * scale);
            using var small = new Bitmap(W, H, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(photo, 0, 0, W, H); }
            BitmapData data = small.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
            var px = new byte[data.Stride * H]; Marshal.Copy(data.Scan0, px, 0, px.Length);
            Clean(px, data.Stride, W, H, W / wide);
            // Rooms and roofs keep their colours: 1 is a room of this floor, 2 a building.
            byte[] kinds = Unpack(Path.Combine(model, bare + ".kinds.gz")); int kindWide = (int)plan["wide"]!, kindHigh = (int)plan["high"]!;
            if (FindHills(kinds, kindWide, kindHigh, px, data.Stride, W, H)) Pack(Path.Combine(model, bare + ".kinds.gz"), kinds);
            if (!looked)
            {
                // The picture from outside comes first.
                looked = true; var light = new double[W * H];
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = y * data.Stride + x * 3; light[y * W + x] = (.11 * px[i] + .59 * px[i + 1] + .3 * px[i + 2]) / 255; }
                water = Water.Find(photos, info, light, W, H);
            }

            bool wet = water is not null && (!inside || (double)image["floor"]! + 2.1 > water.Height);
            byte[]? cells = inside ? Unpack(planFile) : null;
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * data.Stride + x * 3; double b = px[i] / 255.0, g = px[i + 1] / 255.0, r = px[i + 2] / 255.0, l = .11 * b + .59 * g + .3 * r;
                    if (kinds[Math.Min(kindHigh - 1, y * kindHigh / H) * kindWide + Math.Min(kindWide - 1, x * kindWide / W)] == 0 && !keep0) { Summer(ref r, ref g, ref b); l = .11 * b + .59 * g + .3 * r; }
                    if (wet && water!.At((x + .5) / W, (y + .5) / H) is > 0 and var much)
                    {
                        // Darker away from the shore. Floors show the ground below them in the dark, and so the water.
                        double off = 9.0 / W, deep = (water.At((x + .5) / W - off, (y + .5) / H) + water.At((x + .5) / W + off, (y + .5) / H) + water.At((x + .5) / W, (y + .5) / H - off) + water.At((x + .5) / W, (y + .5) / H + off)) / 4;
                        much *= g > r * 1.12 && g > b * 1.12 && !water.Filled ? .35 : .9; double lit = Math.Clamp(l / water.Bottom, .1, 1.15);
                        r += ((.20 - .11 * deep) * lit - r) * much; g += ((.36 - .13 * deep) * lit - g) * much; b += ((.41 - .10 * deep) * lit - b) * much; l = .11 * b + .59 * g + .3 * r;
                    }
                    // Dark parts up, white down to a light grey; colours keep their hue and lose a little strength.
                    double tone = l < .004 ? 0 : (inside ? .74 : .8) * Math.Pow(l, inside ? .74 : .72) / l;
                    double grey = l * tone, keep = .85;
                    r = grey + (r * tone - grey) * keep; g = grey + (g * tone - grey) * keep; b = grey + (b * tone - grey) * keep;
                    r = .045 + r * .955; g = .05 + g * .95; b = .06 + b * .94;
                    if (cells is not null)
                    {
                        double wall = 0, door = 0, tall = 0, flat = 0; const int n = 3;
                        for (int k = 0; k < n * n; k++)
                        {
                            double mx = (x + (k % n + .5) / n) / W * wide, mz = high - (y + (k / n + .5) / n) / H * high;
                            int cx = (int)(mx / cell), cy = planHigh - 1 - (int)(mz / cell);
                            if (cx < 0 || cy < 0 || cx >= planWide || cy >= planHigh) continue;
                            byte c = cells[cy * planWide + cx]; if (c == 3) wall++; else if (c == 4) door++; else if (c == 2) tall++; else if (c == 1) flat++;
                        }
                        // Furniture is cut open too and looks black inside.
                        tall = tall / (n * n) * .85; flat = flat / (n * n) * (l < .1 ? .8 : .25);
                        r += (.40 - r) * tall; g += (.34 - g) * tall; b += (.28 - b) * tall; r += (.56 - r) * flat; g += (.50 - g) * flat; b += (.42 - b) * flat;
                        wall = wall / (n * n) * .92; door = door / (n * n) * .9;
                        r = r * (1 - wall) + .1 * wall; g = g * (1 - wall) + .11 * wall; b = b * (1 - wall) + .13 * wall;
                        r = r * (1 - door) + .8 * door; g = g * (1 - door) + .5 * door; b = b * (1 - door) + .2 * door;
                    }
                    px[i] = To(b); px[i + 1] = To(g); px[i + 2] = To(r);
                }
            });
            Marshal.Copy(px, 0, data.Scan0, px.Length); small.UnlockBits(data);
            string path = Path.Combine(to, file); Save(small, path);
            all += new FileInfo(path).Length; Console.WriteLine($"{file}: {W} x {H}, {new FileInfo(path).Length / 1024} KB");
            var one = new JsonObject { ["file"] = file }; if (inside) one["floor"] = image["floor"]!.DeepClone(); images.Add(one);
        }
        var meta = new JsonObject { ["map"] = map, ["minX"] = info["minX"]!.DeepClone(), ["minZ"] = info["minZ"]!.DeepClone(), ["width"] = info["width"]!.DeepClone(), ["height"] = info["height"]!.DeepClone(), ["images"] = images, ["shaded"] = true, ["north"] = JsonNode.Parse(File.ReadAllText(Path.Combine("maps", map + ".json")))?["north"]?.DeepClone() ?? 0 };
        if (info["stacks"] is { } stacks) { meta["stacks"] = stacks.DeepClone(); meta["stackCell"] = info["stackCell"]!.DeepClone(); }
        File.WriteAllText(Path.Combine(to, "map.json"), meta.ToJsonString());
        Console.WriteLine($"{map}: {all / 1024.0 / 1024:0.0} MB in {to}");

        // The paper sheets in the same size, as the other look.
        string sheets = Path.Combine("output", "outrider", map), paper = Directory.CreateDirectory(Path.Combine("output", "paper", map)).FullName;
        foreach (string file in Directory.GetFiles(sheets, "*.jpg"))
        {
            using var sheet = new Bitmap(file); double scale = Math.Min(1, longest / (double)Math.Max(sheet.Width, sheet.Height));
            using var small = new Bitmap((int)(sheet.Width * scale) & ~3, (int)(sheet.Height * scale) & ~3, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(sheet, 0, 0, small.Width, small.Height); }
            Save(small, Path.Combine(paper, Path.GetFileName(file)));
        }
        File.Copy(Path.Combine(sheets, "map.json"), Path.Combine(paper, "map.json"), true);
    }

    /// <summary>
    /// Takes away litter: small spots that differ from what is around them become like it. Cars, trees, walls and the lines on roads
    /// are larger or longer and stay as they are.
    /// </summary>
    private static void Clean(byte[] px, int stride, int W, int H, double perMetre)
    {
        const int Differs = 13; const double Largest = 3, Longest = 3.4;
        int r = Math.Clamp((int)Math.Round(1.1 * perMetre), 2, 9), half = (2 * r + 1) * (2 * r + 1) / 2; var calm = new byte[px.Length];
        Parallel.For(0, H, y =>
        {
            var count = new int[3, 256];
            Array.Clear(count);
            for (int x = -r; x < W; x++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    int row = Math.Clamp(y + dy, 0, H - 1) * stride, add = row + Math.Min(x + r, W - 1) * 3, gone = row + Math.Max(x - r - 1, 0) * 3;
                    for (int c = 0; c < 3; c++) { count[c, px[add + c]]++; if (x > 0) count[c, px[gone + c]]--; else if (x == -r) for (int k = 0; k < r; k++) count[c, px[row + c]]++; }
                }
                if (x < 0) continue;
                for (int c = 0; c < 3; c++) { int sum = 0, v = 0, all = 0; for (int k = 0; k < 256; k++) all += count[c, k]; while ((sum += count[c, v]) <= all / 2) v++; calm[y * stride + x * 3 + c] = (byte)v; }
            }
        });
        var spots = new Grid(W, H);
        bool[] odd = spots.Mask(i => { int p = i / W * stride + i % W * 3; return Math.Abs(px[p] - calm[p]) + Math.Abs(px[p + 1] - calm[p + 1]) + Math.Abs(px[p + 2] - calm[p + 2]) > Differs * 3; });
        foreach (List<int> part in spots.Parts(odd))
        {
            if (part.Count > Largest * perMetre * perMetre) continue;
            int wide = part.Max(i => i % W) - part.Min(i => i % W) + 1, high = part.Max(i => i / W) - part.Min(i => i / W) + 1;
            if (Math.Max(wide, high) > Longest * perMetre) continue;
            // One pixel more, because the edge of a spot is half as strong.
            foreach (int i in part) for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
            {
                int x = i % W + dx, y = i / W + dy; if (x < 0 || y < 0 || x >= W || y >= H || (dx, dy) != (0, 0) && odd[y * W + x]) continue;
                int p = y * stride + x * 3; px[p] = calm[p]; px[p + 1] = calm[p + 1]; px[p + 2] = calm[p + 2];
            }
        }
    }

    /// <summary>On paper: a blue wash with an ink shore and a few waves.</summary>
    /// <param name="px">Blue, green, red, alpha of the sheet, border included.</param>
    /// <param name="floor">Null for the picture from outside.</param>
    /// <param name="edge">Width of the border in metres.</param>
    public static void DrawWater(byte[] px, int W, int H, Water water, float? floor, JsonNode info, double edge)
    {
        if (floor + 2.1 <= water.Height) return;
        double own = (double)info["width"]!, tall = (double)info["height"]!, wide = own + 2 * edge, high = tall + 2 * edge, left = -edge, top = -edge;
        double At(double mx, double my) => water.At(mx / own, my / tall);
        Parallel.For(0, H, y => { for (int x = 0; x < W; x++)
        {
            double mx = left + (x + .5) / W * wide, my = top + (y + .5) / H * high, much = At(mx, my), shore = 0;
            foreach ((double a, double b) in new[] { (-.45, 0.0), (.45, 0.0), (0.0, -.45), (0.0, .45) }) shore = Math.Max(shore, Math.Abs(At(mx + a, my + b) - much));
            if (much < .02 && shore < .02) continue;
            int i = (y * W + x) * 4; double lum = Math.Clamp((.11 * px[i] + .59 * px[i + 1] + .3 * px[i + 2]) / 255 / .58, water.Filled ? .95 : .8, water.Filled ? 1.04 : 1.12);
            double row = (my + .55 * Math.Sin(mx * 1.5)) / 4.2, line = Math.Abs(row - Math.Round(row)) * 4.2; long at = (long)Math.Round(row) * 7919 + (long)Math.Floor(mx / 5.5) * 104729;
            double wave = much > .98 && Math.Abs(at * 2654435761L >> 7) % 10 < 4 && At(mx - 3, my) > .9 && At(mx + 3, my) > .9 ? Math.Clamp((.3 - line) / .15, 0, 1) * .55 : 0;
            double ink = Math.Clamp(Math.Max(shore * 1.6, wave), 0, .9);
            void Mix(int c, double blue, double dark) { double v = px[i + c] / 255.0; v += (blue * lum - v) * much; v += (dark - v) * ink; px[i + c] = To(v); }
            Mix(2, .44, .14); Mix(1, .60, .17); Mix(0, .66, .20);
        } });
    }

    /// <summary>Hills without measured heights were taken for buildings. A real building is not covered with leaves and grass.</summary>
    private static bool FindHills(byte[] kinds, int wide, int high, byte[] px, int stride, int W, int H)
    {
        var seen = new bool[kinds.Length]; bool found = false; var part = new List<int>();
        for (int s = 0; s < kinds.Length; s++)
        {
            if (kinds[s] == 0 || seen[s]) continue;
            part.Clear(); part.Add(s); seen[s] = true; int plants = 0; bool atEdge = false; var tiles = new Dictionary<int, (int All, int Plants)>();
            for (int n = 0; n < part.Count; n++)
            {
                int c = part[n], cx = c % wide, cy = c / wide;
                foreach ((int x, int y) in new[] { (cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1) })
                    if (x >= 0 && y >= 0 && x < wide && y < high && kinds[y * wide + x] != 0 && !seen[y * wide + x]) { seen[y * wide + x] = true; part.Add(y * wide + x); }
                int i = Math.Min(H - 1, cy * H / high) * stride + Math.Min(W - 1, cx * W / wide) * 3;
                bool plant = Autumn(px[i + 2] / 255.0, px[i + 1] / 255.0, px[i] / 255.0) > .4; if (plant) plants++;
                atEdge |= cx == 0 || cy == 0 || cx == wide - 1 || cy == high - 1;
                int tile = cy / 12 * wide + cx / 12; (int a, int b) = tiles.GetValueOrDefault(tile); tiles[tile] = (a + 1, plant ? b + 1 : b);
            }
            if (part.Count > 150 && plants > part.Count * .3) { found = true; foreach (int c in part) kinds[c] = 0; }
            // Ground behind the edge of the map can hang together with a bridge or wall: decide piece by piece.
            else if (atEdge) foreach (int c in part) { (int a, int b) = tiles[c / wide / 12 * wide + c % wide / 12]; if (b > a * .5) { found = true; kinds[c] = 0; } }
        }
        return found;
    }

    /// <summary>Leaves and grass, in autumn or summer; bare earth and river beds are paler.</summary>
    public static bool IsPlant(double r, double g, double b, bool autumn = true) => autumn && Autumn(r / 255, g / 255, b / 255) > .5 || g > 1.1 * r && g > 1.1 * b && g > 20;

    private static double Autumn(double r, double g, double b)
    {
        double most = Math.Max(r, Math.Max(g, b)), range = most - Math.Min(r, Math.Min(g, b));
        if (range < .02 || most != r || g < b) return 0;
        return Math.Clamp((range / most - .3) / .18, 0, 1) * Math.Clamp((60 * (g - b) / range - 8) / 10, 0, 1) * Math.Clamp((.95 - most) / .12, 0, 1);
    }

    /// <summary>The game was scanned in autumn: strong orange and brown of leaves and grass become green of the same brightness.</summary>
    private static void Summer(ref double r, ref double g, ref double b)
    {
        double much = Autumn(r, g, b);
        if (much <= 0) return;
        double range = r - Math.Min(g, b), hue = 60 * (g - b) / range, strong = range / r;
        // Red leaves become a deep green, yellow ones a light one.
        double to = 100 - (hue - 8) * .5, s = strong * .62, light = .3 * r + .59 * g + .11 * b;
        double x = 1 - Math.Abs(to / 60 % 2 - 1), nr = to < 60 ? 1 : x, ng = to < 60 ? x : 1, nb = 0.0;
        nr = 1 - s + s * nr; ng = 1 - s + s * ng; nb = 1 - s + s * nb;
        double k = light / (.3 * nr + .59 * ng + .11 * nb);
        r += (nr * k - r) * much; g += (ng * k - g) * much; b += (nb * k - b) * much;
    }

    private static void Save(Bitmap picture, string path)
    {
        using var settings = new EncoderParameters(1); settings.Param[0] = new EncoderParameter(Encoder.Quality, 62L);
        picture.Save(path, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), settings);
    }

    private static byte To(double v) => (byte)Math.Clamp(v * 255 + .5, 0, 255);

    private static void Pack(string file, byte[] bytes) { using var to = new GZipStream(File.Create(file), CompressionLevel.Optimal); to.Write(bytes); }

    private static byte[] Unpack(string file)
    {
        using var from = new GZipStream(File.OpenRead(file), CompressionMode.Decompress); using var into = new MemoryStream(); from.CopyTo(into); return into.ToArray();
    }
}
