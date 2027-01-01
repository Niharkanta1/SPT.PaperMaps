using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text.Json.Nodes;

/// <summary>
/// The axes of the game do not follow its compass. Scans have +Z at the top; here everything that was measured and set by hand is turned,
/// so that the sheet can be drawn with north at the top and all writing upright. "north" in maps/&lt;map&gt;.json is the direction of north in
/// the game's own degrees, clockwise from +Z, as in LevelSettings._northDirection of its scene.
/// The turned copy lies in output/north, which is the folder to draw in.
/// </summary>
static class North
{
    public static void Make(string map)
    {
        string photos = Path.Combine("photos", map), root = Path.Combine("output", "north"), to = Path.Combine(root, "photos", map);
        JsonObject sheet = JsonNode.Parse(File.ReadAllText(Path.Combine("maps", map + ".json")))!.AsObject(), info = JsonNode.Parse(File.ReadAllText(Path.Combine(photos, "map.json")))!.AsObject();
        int north = sheet["north"] is { } set ? (int)set : throw new InvalidOperationException($"maps/{map}.json does not say where north is.");
        if (north is not (0 or 90 or 180 or 270)) throw new InvalidOperationException("Only quarter turns are possible.");
        if (Directory.Exists(to)) Directory.Delete(to, true);
        Directory.CreateDirectory(to); Directory.CreateDirectory(Path.Combine(root, "maps"));

        foreach (JsonNode? image in info["images"]!.AsArray())
        {
            string file = (string)image!["file"]!;
            foreach (string one in new[] { file, "before/" + file }) if (File.Exists(Path.Combine(photos, one))) Photo(Straight.Of(photos, one), Path.Combine(to, one), north);
            if ((string?)image["heights"] is { } heights) Cells(photos, to, heights, (int)info["heightsWide"]!, (int)info["heightsHigh"]!, 2, north);
            if ((string?)image["walls"] is { } walls) Cells(photos, to, walls, (int)info["wallsWide"]!, (int)info["wallsHigh"]!, 1, north);
        }

        if ((string?)info["water"] is { } water) Cells(photos, to, water, (int)info["heightsWide"]!, (int)info["heightsHigh"]!, 2, north);
        double x = (double)info["minX"]!, z = (double)info["minZ"]!, wide = (double)info["width"]!, high = (double)info["height"]!;
        (double ax, double az) = Turn(x, z, north); (double bx, double bz) = Turn(x + wide, z + high, north);
        info["minX"] = Math.Round(Math.Min(ax, bx), 2); info["minZ"] = Math.Round(Math.Min(az, bz), 2); info["north"] = north;
        if (north % 180 != 0) foreach ((string a, string b) in new[] { ("width", "height"), ("heightsWide", "heightsHigh"), ("wallsWide", "wallsHigh") }) { JsonNode was = info[a]!.DeepClone(); info[a] = info[b]!.DeepClone(); info[b] = was; }
        // "stacks" stay as they are: they are looked up with places of the game.
        File.WriteAllText(Path.Combine(to, "map.json"), info.ToJsonString());

        foreach (string list in new[] { "exits", "notes", "markers" }) foreach (JsonNode? place in sheet[list] as JsonArray ?? [])
        {
            (double px, double pz) = Turn((double)place!["x"]!, (double)place["z"]!, north); place["x"] = px; place["z"] = pz;
            if (place["arrow"] is JsonArray arrow) Point(arrow, north);
        }

        foreach (JsonNode? way in sheet["paths"] as JsonArray ?? []) foreach (JsonNode? point in way!["points"]!.AsArray()) Point(point!.AsArray(), north);
        foreach (JsonNode? lake in sheet["lakes"] as JsonArray ?? []) Point(lake!.AsArray(), north);
        foreach (JsonNode? river in sheet["rivers"] as JsonArray ?? []) foreach (JsonNode? point in river!.AsArray()) Point(point!.AsArray(), north);
        foreach (JsonNode? shot in sheet["pictures"] as JsonArray ?? [])
        {
            // Shares of the sheet from its top left. The camera still looks at the same side of the landmark.
            double sx = (double)shot!["x"]!, sy = (double)shot["y"]!; (sx, sy) = north switch { 90 => (sy, 1 - sx), 180 => (1 - sx, 1 - sy), 270 => (1 - sy, sx), _ => (sx, sy) };
            shot["x"] = Math.Round(sx, 4); shot["y"] = Math.Round(sy, 4); shot["from"] = ((shot["from"] is { } from ? (double)from : 30) - north + 360) % 360;
        }

        File.WriteAllText(Path.Combine(root, "maps", map + ".json"), sheet.ToJsonString());
        Console.WriteLine($"{map}: turned, north was at {north} degrees.");
    }

    /// <summary>From X and Z of the game to right and up on a sheet with north at the top.</summary>
    private static (double X, double Z) Turn(double x, double z, int north) => north switch { 90 => (-z, x), 180 => (-x, -z), 270 => (z, -x), _ => (x, z) };

    private static void Point(JsonArray point, int north) { (double x, double z) = Turn((double)point[0]!, (double)point[1]!, north); point[0] = x; point[1] = z; }

    private static void Photo(string from, string to, int north)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        using var photo = new Bitmap(from);
        photo.RotateFlip(north switch { 90 => RotateFlipType.Rotate270FlipNone, 180 => RotateFlipType.Rotate180FlipNone, 270 => RotateFlipType.Rotate90FlipNone, _ => RotateFlipType.RotateNoneFlipNone });
        using var settings = new EncoderParameters(1); settings.Param[0] = new EncoderParameter(Encoder.Quality, 97L);
        photo.Save(to, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), settings);
    }

    private static void Cells(string folder, string to, string file, int wide, int high, int size, int north)
    {
        using var all = new MemoryStream(); using (var from = new GZipStream(File.OpenRead(Path.Combine(folder, file)), CompressionMode.Decompress)) from.CopyTo(all);
        byte[] old = all.ToArray(); if (old.Length != wide * high * size) throw new InvalidDataException($"{file} has {old.Length} bytes, not {wide} x {high} x {size}.");
        var turned = new byte[old.Length]; int across = north % 180 == 0 ? wide : high;
        for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++)
        {
            (int a, int b) = north switch { 90 => (y, wide - 1 - x), 180 => (wide - 1 - x, high - 1 - y), 270 => (high - 1 - y, x), _ => (x, y) };
            Array.Copy(old, (y * wide + x) * size, turned, (b * across + a) * size, size);
        }

        using var packed = new GZipStream(File.Create(Path.Combine(to, file)), CompressionLevel.Fastest); packed.Write(turned);
    }
}
