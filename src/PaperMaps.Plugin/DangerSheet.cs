namespace PaperMaps;

public enum DangerKind
{
    Mines = 1,
    Snipers = 2,
}

/// <param name="Outline">X and z of its corners in metres, one after another.</param>
public sealed record DangerArea(DangerKind Kind, float[] Outline)
{
    /// <summary>The outline of a box seen from above, whichever way it is turned.</summary>
    public static float[] Around(IEnumerable<(float X, float Z)> corners)
    {
        (float X, float Z)[] all = [.. corners.Distinct().OrderBy(point => point.X).ThenBy(point => point.Z)];
        if (all.Length < 3)
        {
            return [];
        }

        var hull = new List<(float X, float Z)>();
        foreach ((float X, float Z)[] row in new[] { all, [.. all.Reverse()] })
        {
            int first = hull.Count;
            foreach ((float X, float Z) point in row)
            {
                while (hull.Count >= first + 2 && Turn(hull[^2], hull[^1], point) <= 1e-4f)
                {
                    hull.RemoveAt(hull.Count - 1);
                }

                hull.Add(point);
            }

            hull.RemoveAt(hull.Count - 1);
        }

        return hull.Count < 3 ? [] : [.. hull.SelectMany(point => new[] { point.X, point.Z })];
    }

    private static float Turn((float X, float Z) a, (float X, float Z) b, (float X, float Z) c) => (b.X - a.X) * (c.Z - a.Z) - (b.Z - a.Z) * (c.X - a.X);
}

/// <param name="X">A place inside the area, near its middle.</param>
public sealed record DangerSign(DangerKind Kind, float X, float Z);

/// <summary>
/// All dangerous ground of a map as one picture in red pencil, so that areas that overlap become one. Mines are hatched both ways,
/// ground under fire one way. Free of game code, because it is worked out beside the game.
/// </summary>
public sealed record DangerSheet(int Wide, int High, byte[] Pixels, List<DangerSign> Signs)
{
    private const int Red = 158, Green = 30, Blue = 22;

    /// <summary>Areas of one kind that are closer than this part of the map share a sign.</summary>
    private const float SignsApart = 0.12f;

    /// <summary>Width of the worn paper around the drawn frame, as part of the longer side.</summary>
    private const float Border = 0.0385f;

    /// <summary>Four bytes a pixel, the lowest row first, as the game wants it.</summary>
    public static DangerSheet Draw(IReadOnlyList<DangerArea> areas, float minX, float minZ, float width, float height, int longest = 2048)
    {
        float perMetre = longest / Math.Max(width, height);
        int w = Math.Max(4, (int)(width * perMetre) / 4 * 4), h = Math.Max(4, (int)(height * perMetre) / 4 * 4);
        var kinds = new byte[w * h];

        // Mines last, because they kill at once.
        foreach (DangerArea area in areas.OrderByDescending(area => area.Kind))
        {
            Fill(kinds, w, h, [.. area.Outline.Select((value, i) => i % 2 == 0 ? (value - minX) * w / width : (value - minZ) * h / height)], (byte)area.Kind);
        }

        int border = (int)(Border * Math.Max(w, h));
        for (int i = 0; i < kinds.Length; i++)
        {
            int x = i % w, y = i / w;
            if (x < border || y < border || x >= w - border || y >= h - border)
            {
                kinds[i] = 0;
            }
        }

        return new DangerSheet(w, h, Paint(kinds, w, h), FindSigns(kinds, w, h, minX, minZ, width, height));
    }

    /// <summary>Middles of groups in which every point is near another one.</summary>
    public static List<(float X, float Z, int Count)> Groups(IReadOnlyList<(float X, float Z)> points, float reach)
    {
        var groups = new List<(float X, float Z, int Count)>();
        var left = new List<(float X, float Z)>(points);
        while (left.Count > 0)
        {
            var group = new List<(float X, float Z)> { left[^1] };
            left.RemoveAt(left.Count - 1);
            for (int i = 0; i < group.Count; i++)
            {
                (float x, float z) = group[i];
                group.AddRange(left.Where(IsNear));
                left.RemoveAll(IsNear);
                bool IsNear((float X, float Z) other) => (other.X - x) * (other.X - x) + (other.Z - z) * (other.Z - z) <= reach * reach;
            }

            groups.Add((group.Average(point => point.X), group.Average(point => point.Z), group.Count));
        }

        return groups;
    }

    private static void Fill(byte[] kinds, int w, int h, float[] shape, byte kind)
    {
        if (shape.Length < 6)
        {
            return;
        }

        float low = float.MaxValue, top = float.MinValue;
        for (int i = 1; i < shape.Length; i += 2)
        {
            (low, top) = (Math.Min(low, shape[i]), Math.Max(top, shape[i]));
        }

        for (int y = Math.Max(0, (int)low); y < h && y <= top; y++)
        {
            float from = float.MaxValue, to = float.MinValue, line = y + .5f;
            for (int i = 0; i < shape.Length; i += 2)
            {
                float ax = shape[i], ay = shape[i + 1], bx = shape[(i + 2) % shape.Length], by = shape[(i + 3) % shape.Length];
                if ((ay <= line) != (by <= line))
                {
                    float x = ax + (line - ay) / (by - ay) * (bx - ax);
                    (from, to) = (Math.Min(from, x), Math.Max(to, x));
                }
            }

            for (int x = Math.Max(0, (int)MathF.Ceiling(from - .5f)); x < w && x + .5f <= to; x++)
            {
                kinds[y * w + x] = kind;
            }
        }
    }

    private static byte[] Paint(byte[] kinds, int w, int h)
    {
        const int apart = 22;
        var pixels = new byte[w * h * 4];
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                byte kind = kinds[i];
                if (kind == 0)
                {
                    // The same colour everywhere, or the game mixes black into the edges.
                    (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2]) = (Red, Green, Blue);
                    continue;
                }

                // A hand is never quite straight, and a pencil does not cover evenly.
                float sway = 1.6f * MathF.Sin(x * .021f + y * .013f) + 1.1f * MathF.Sin(y * .047f - x * .009f);
                float stroke = Stroke(x + y + sway);
                if (kind == (byte)DangerKind.Mines)
                {
                    stroke = Math.Max(stroke, Stroke(x - y + sway + 100 * apart));
                }

                bool edge = false;
                for (int by = -2; by <= 2 && !edge; by++)
                {
                    for (int bx = -2; bx <= 2 && !edge; bx++)
                    {
                        int ox = x + bx, oy = y + by;
                        edge = ox >= 0 && oy >= 0 && ox < w && oy < h && kinds[oy * w + ox] != kind;
                    }
                }

                uint grain = (uint)(x * 374761393 + y * 668265263);
                grain = (grain ^ (grain >> 13)) * 1274126177;
                float cover = (edge ? .8f : .09f + .47f * stroke) * (.82f + .18f * ((grain >> 16) & 255) / 255f);
                (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = (Red, Green, Blue, (byte)(cover * 255));
            }
        });
        return pixels;

        static float Stroke(float along) => Math.Clamp(2.1f - Math.Abs((along + 1000 * apart) % apart - apart / 2f), 0, 1);
    }

    private static List<DangerSign> FindSigns(byte[] kinds, int w, int h, float minX, float minZ, float width, float height)
    {
        // Coarse, because only the middle of each area counts.
        const int step = 8;
        int cw = w / step, ch = h / step;
        var seen = new bool[cw * ch];
        var parts = new List<(byte Kind, List<int> Cells)>();
        for (int s = 0; s < seen.Length; s++)
        {
            byte kind = At(s);
            if (seen[s] || kind == 0)
            {
                continue;
            }

            var cells = new List<int> { s };
            seen[s] = true;
            for (int i = 0; i < cells.Count; i++)
            {
                int x = cells[i] % cw, y = cells[i] / cw;
                foreach ((int a, int b) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                {
                    if (a >= 0 && b >= 0 && a < cw && b < ch && !seen[b * cw + a] && At(b * cw + a) == kind)
                    {
                        seen[b * cw + a] = true;
                        cells.Add(b * cw + a);
                    }
                }
            }

            parts.Add((kind, cells));
        }

        var signs = new List<DangerSign>();
        foreach ((byte kind, List<int> cells) in parts.OrderByDescending(part => part.Cells.Count))
        {
            double mx = cells.Average(cell => cell % cw), my = cells.Average(cell => cell / cw);
            int middle = cells.MinBy(cell => Math.Pow(cell % cw - mx, 2) + Math.Pow(cell / cw - my, 2));
            var sign = new DangerSign((DangerKind)kind, minX + (middle % cw + .5f) * step * width / w, minZ + (middle / cw + .5f) * step * height / h);
            float apart = SignsApart * Math.Max(width, height);
            if (!signs.Exists(other => other.Kind == sign.Kind && Math.Pow(other.X - sign.X, 2) + Math.Pow(other.Z - sign.Z, 2) < apart * apart))
            {
                signs.Add(sign);
            }
        }

        return signs;

        byte At(int cell) => kinds[(cell / cw * step + step / 2) * w + cell % cw * step + step / 2];
    }
}
