namespace PaperMaps;

/// <summary>Where signs stand at the edge of the map for places that lie outside of it. Counted from the middle of the map, up is positive.</summary>
public static class EdgeSigns
{
    /// <summary>A sign that would cover another one moves along the edge, this many half steps at most to each side.</summary>
    private const int MostSteps = 8;

    /// <summary>The place where the straight way from a point to a target outside crosses the edge.</summary>
    /// <param name="wide">Half the width between the edges on which signs stand; high is half the height.</param>
    public static (float X, float Y) Cross((float X, float Y) from, (float X, float Y) to, float wide, float high)
    {
        // From the middle, when the map was moved away from you.
        if (Math.Abs(from.X) > wide || Math.Abs(from.Y) > high)
        {
            from = (0, 0);
        }

        (float x, float y) = (to.X - from.X, to.Y - from.Y);
        float part = 1;
        if (x != 0)
        {
            part = Math.Min(part, (Math.Sign(x) * wide - from.X) / x);
        }

        if (y != 0)
        {
            part = Math.Min(part, (Math.Sign(y) * high - from.Y) / y);
        }

        return (from.X + x * part, from.Y + y * part);
    }

    /// <summary>Moves signs along the edge until none covers another. The first ones have the first choice.</summary>
    /// <returns>Null for a sign without room.</returns>
    public static (float X, float Y)?[] Arrange(IReadOnlyList<(float X, float Y)> wanted, float wide, float high, float gap)
    {
        var placed = new (float X, float Y)?[wanted.Count];
        for (int i = 0; i < wanted.Count; i++)
        {
            float at = Along(wanted[i], wide, high);
            for (int step = 0; step <= MostSteps * 2 && placed[i] is null; step++)
            {
                (float X, float Y) spot = step == 0 ? wanted[i] : At(at + (step + 1) / 2 * gap / 2 * (step % 2 == 0 ? -1 : 1), wide, high);
                bool free = true;
                for (int j = 0; j < i && free; j++)
                {
                    free = placed[j] is not { } other || MathF.Sqrt((other.X - spot.X) * (other.X - spot.X) + (other.Y - spot.Y) * (other.Y - spot.Y)) >= gap * .95f;
                }

                if (free)
                {
                    placed[i] = spot;
                }
            }
        }

        return placed;
    }

    /// <summary>Degrees against the clock from "up".</summary>
    public static float Turn((float X, float Y) from, (float X, float Y) to) => MathF.Atan2(from.X - to.X, to.Y - from.Y) * 180 / MathF.PI;

    /// <summary>Metres in steps that can be read while walking.</summary>
    public static int Rounded(float metres) => metres < 100 ? (int)MathF.Round(metres / 5) * 5 : (int)MathF.Round(metres / 10) * 10;

    /// <summary>The way along the edge, against the clock from the lower left corner.</summary>
    private static float Along((float X, float Y) at, float wide, float high)
    {
        float below = Math.Abs(at.Y + high), right = Math.Abs(at.X - wide), above = Math.Abs(at.Y - high), left = Math.Abs(at.X + wide), least = Math.Min(Math.Min(below, above), Math.Min(left, right));
        return least == below ? at.X + wide
            : least == right ? 2 * wide + at.Y + high
            : least == above ? 2 * wide + 2 * high + wide - at.X
            : 4 * wide + 2 * high + high - at.Y;
    }

    private static (float X, float Y) At(float along, float wide, float high)
    {
        float round = 4 * (wide + high);
        along = (along % round + round) % round;
        return along < 2 * wide ? (along - wide, -high)
            : along < 2 * wide + 2 * high ? (wide, along - 2 * wide - high)
            : along < 4 * wide + 2 * high ? (3 * wide + 2 * high - along, high)
            : (-wide, 4 * wide + 3 * high - along);
    }
}
