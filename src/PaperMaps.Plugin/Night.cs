namespace PaperMaps;

/// <summary>When the map gets its night colours.</summary>
public enum NightColours
{
    AtNight,
    Always,
    Never,
}

/// <summary>What the map is read with in the dark.</summary>
public enum NightLamp
{
    Torch,
    RedTorch,
    Moonlight,
}

/// <summary>The cone of a torch on paper: how much darkness lies over each place.</summary>
public static class Beam
{
    /// <summary>The picture reaches this many times the radius of the beam to each side. Everything beyond is as dark as its rim.</summary>
    public const float Reach = 1.6f;
    private const float Darkest = .965f;

    /// <param name="away">Distance from the middle; 1 is the edge of the beam.</param>
    /// <returns>0 is lit, 1 is black.</returns>
    public static float Shade(float away)
    {
        float t = Math.Clamp((away - .3f) / .95f, 0, 1), dark = Darkest * t * t * (3 - 2 * t);

        // The mirror of a torch throws a faint ring around the spot.
        float ring = (away - .84f) / .07f;
        return Math.Max(0, dark - .07f * MathF.Exp(-ring * ring));
    }

    /// <returns>Red, green, blue and alpha of a square picture.</returns>
    public static byte[] Picture(int size)
    {
        var pixels = new byte[size * size * 4];
        var random = new Random(5);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = ((x + .5f) / size * 2 - 1) * Reach, dy = ((y + .5f) / size * 2 - 1) * Reach, turn = MathF.Atan2(dy, dx);
                float away = MathF.Sqrt(dx * dx + dy * dy) * (1 + .018f * MathF.Sin(3 * turn + 1) + .011f * MathF.Sin(7 * turn));
                int i = (y * size + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2]) = (5, 7, 14);

                // Noise hides the steps between shades. The rim has none, because it is stretched over the rest of the map.
                bool rim = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                pixels[i + 3] = (byte)Math.Clamp(Shade(rim ? 9 : away) * 255 + (rim ? 0 : random.NextSingle()), 0, 255);
            }
        }

        return pixels;
    }
}

/// <summary>How dark it is outside, by the clock of the raid.</summary>
public static class Night
{
    /// <returns>0 by day, 1 at night, and between in the hour of dusk and of dawn.</returns>
    /// <param name="hour">Hours since midnight.</param>
    public static float Of(string map, float hour) => map.ToLowerInvariant() switch
    {
        // The light there does not follow the clock.
        "factory4_day" or "laboratory" or "labyrinth" => 0,
        "factory4_night" => 1,
        _ => hour >= 12 ? Math.Clamp(hour - 21, 0, 1) : Math.Clamp(6 - hour, 0, 1),
    };
}
