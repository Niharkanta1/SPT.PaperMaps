using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

/// <summary>
/// Outrider before 0.33.0 took every tile of a picture so that a plane high above the roofs fitted exactly. The ground is farther from
/// the camera, so each tile showed too much of it, and near the edges of the tiles it was up to 7 m out of place. The measured heights
/// tell by how much. The raw photos stay as they are; the corrected ones go to output/straight.
/// </summary>
static class Straight
{
    private const int Tile = 1024;

    /// <summary>How the camera stood: its distance in tiles, and how far the plane lay above the highest place for bots or the floor.</summary>
    private const double Away = 15, AboveRoofs = 200, AboveFloor = 2.1;

    /// <returns>The corrected photo if there is one.</returns>
    public static string Of(string folder, string file)
    {
        string better = Path.Combine("output", "straight", Path.GetFileName(folder), file);
        return File.Exists(better) ? better : Path.Combine(folder, file);
    }

    public static void Make(string map)
    {
        string photos = Path.Combine("photos", map); JsonNode info = JsonNode.Parse(File.ReadAllText(Path.Combine(photos, "map.json")))!;
        if ((bool?)info["straight"] == true) { Console.WriteLine($"{map} is straight already."); return; }
        var images = info["images"]!.AsArray().Select(image => (File: (string)image!["file"]!, Floor: (double?)image["floor"], Heights: (string?)image["heights"])).ToList();
        double roofs = images.Max(image => image.Floor ?? double.MinValue) + 1 + AboveRoofs;
        foreach (string sub in new[] { "", "before" })
            Parallel.ForEach(images.Where(image => image.Heights is not null && File.Exists(Path.Combine(photos, sub, image.File))), new ParallelOptions { MaxDegreeOfParallelism = 3 }, image =>
                One(photos, Path.Combine(sub, image.File), image.Heights!, image.Floor + AboveFloor ?? roofs, info, Path.Combine("output", "straight", map)));
    }

    private static void One(string photos, string file, string heightFile, double top, JsonNode info, string to)
    {
        int wide = (int)info["heightsWide"]!, high = (int)info["heightsHigh"]!; double from = (double)info["heightsFrom"]!, step = (double)info["heightStep"]!;
        float[] heights = Fill(Read(Path.Combine(photos, heightFile)), wide, high, from, step);
        using var photo = new Bitmap(Path.Combine(photos, file)); int W = photo.Width, H = photo.Height;
        if (W % Tile != 0 || H % Tile != 0) { Console.WriteLine($"{file}: unknown size, left as it is."); return; }
        double tile = (double)info["width"]! / (W / Tile), distance = tile * Away; var all = new Rectangle(0, 0, W, H);
        BitmapData data = photo.LockBits(all, ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb); int stride = data.Stride;
        var px = new byte[stride * H]; Marshal.Copy(data.Scan0, px, 0, px.Length); var made = new byte[px.Length]; double most = 0;
        for (int y = 0; y < H; y++)
        {
            double middleY = (y / Tile + .5) * Tile, hy = (y + .5) / H * high;
            for (int x = 0; x < W; x++)
            {
                double middleX = (x / Tile + .5) * Tile, hx = (x + .5) / W * wide;
                double shrink = distance / (distance + top - heights[Math.Min(high - 1, (int)hy) * wide + Math.Min(wide - 1, (int)hx)]);
                double sx = middleX + (x + .5 - middleX) * shrink - .5, sy = middleY + (y + .5 - middleY) * shrink - .5;
                most = Math.Max(most, Math.Abs(sx - x) * tile / Tile);
                int ix = Math.Clamp((int)Math.Floor(sx), 0, W - 2), iy = Math.Clamp((int)Math.Floor(sy), 0, H - 2); double fx = Math.Clamp(sx - ix, 0, 1), fy = Math.Clamp(sy - iy, 0, 1);
                // Do not mix pixels of two tiles.
                if ((ix + 1) % Tile == 0) fx = x / Tile > ix / Tile ? 1 : 0;
                if ((iy + 1) % Tile == 0) fy = y / Tile > iy / Tile ? 1 : 0;
                int a = iy * stride + ix * 3, b = a + stride, o = y * stride + x * 3;
                for (int c = 0; c < 3; c++) made[o + c] = (byte)((px[a + c] * (1 - fx) + px[a + 3 + c] * fx) * (1 - fy) + (px[b + c] * (1 - fx) + px[b + 3 + c] * fx) * fy + .5);
            }
        }

        Marshal.Copy(made, 0, data.Scan0, made.Length); photo.UnlockBits(data);
        string path = Path.Combine(to, file); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var settings = new EncoderParameters(1); settings.Param[0] = new EncoderParameter(Encoder.Quality, 93L);
        photo.Save(path, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), settings);
        Console.WriteLine($"{file}: moved by up to {most:0.0} m.");
    }

    /// <summary>Where nothing was measured, the nearest known height is close enough.</summary>
    private static float[] Fill(ushort[] raw, int wide, int high, double from, double step)
    {
        var heights = new float[raw.Length]; var known = new bool[raw.Length]; var next = new Queue<int>();
        for (int i = 0; i < raw.Length; i++) if (raw[i] != 0) { heights[i] = (float)(from + (raw[i] - 1) * step); known[i] = true; next.Enqueue(i); }
        while (next.TryDequeue(out int c))
        {
            int x = c % wide, y = c / wide;
            foreach ((int a, int b) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                if (a >= 0 && b >= 0 && a < wide && b < high && !known[b * wide + a]) { known[b * wide + a] = true; heights[b * wide + a] = heights[c]; next.Enqueue(b * wide + a); }
        }

        return heights;
    }

    private static ushort[] Read(string file)
    {
        using var from = new GZipStream(File.OpenRead(file), CompressionMode.Decompress); using var into = new MemoryStream(); from.CopyTo(into);
        var values = new ushort[into.Length / 2]; Buffer.BlockCopy(into.GetBuffer(), 0, values, 0, values.Length * 2); return values;
    }
}
