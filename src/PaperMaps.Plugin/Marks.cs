using System.Text.Json;
using System.Text.Json.Serialization;

namespace PaperMaps;

/// <summary>The numbers are saved in files and sent to others, so never change them.</summary>
public enum MarkKind
{
    Line = 0,
    Cross = 1,
    Danger = 2,
    Loot = 3,
    Meet = 4,
    Watch = 5,
}

/// <summary>Something drawn on a map. A line has many points, everything else has one.</summary>
public sealed class Mark
{
    public const int MostPoints = 200;
    public const int Colours = 4;

    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("kind")]
    public int Kind { get; set; }

    [JsonPropertyName("colour")]
    public int Colour { get; set; }

    /// <summary>East and north in metres, one after the other.</summary>
    [JsonPropertyName("points")]
    public float[] Points { get; set; } = [];

    /// <summary>It is still there in the next raid.</summary>
    [JsonPropertyName("kept")]
    public bool Kept { get; set; }

    /// <summary>The name of the teammate who drew it; nothing for your own.</summary>
    [JsonPropertyName("by")]
    public string? By { get; set; }

    /// <summary>Files can be edited and other computers can send anything, so everything is checked.</summary>
    [JsonIgnore]
    public bool IsValid =>
        Id is { Length: > 0 and <= 40 } && Kind is >= 0 and <= (int)MarkKind.Watch && Colour is >= 0 and < Colours && (By?.Length ?? 0) <= 40
        && Points is { Length: >= 2 } points && points.Length % 2 == 0 && points.Length <= MostPoints * 2 && (Kind == (int)MarkKind.Line ? points.Length >= 4 : points.Length == 2)
        && Array.TrueForAll(points, value => float.IsFinite(value) && Math.Abs(value) < 100_000);

    /// <summary>How far a place is from it, in metres.</summary>
    public float DistanceTo(float x, float z)
    {
        float least = MathF.Sqrt(Square(Points[0] - x) + Square(Points[1] - z));
        for (int i = 2; i < Points.Length; i += 2)
        {
            least = Math.Min(least, Pen.Distance(x, z, Points[i - 2], Points[i - 1], Points[i], Points[i + 1]));
        }

        return least;
    }

    private static float Square(float value) => value * value;
}

/// <summary>Turns the path of the mouse into a line with few points.</summary>
public static class Pen
{
    public static float Distance(float x, float z, float ax, float az, float bx, float bz)
    {
        float dx = bx - ax, dz = bz - az, long2 = dx * dx + dz * dz;
        float k = long2 <= 0 ? 0 : Math.Clamp(((x - ax) * dx + (z - az) * dz) / long2, 0, 1);
        float ox = ax + dx * k - x, oz = az + dz * k - z;
        return MathF.Sqrt(ox * ox + oz * oz);
    }

    /// <param name="off">How far the line may be off, in metres.</param>
    public static float[] Simplify(IReadOnlyList<float> points, float off)
    {
        while (true)
        {
            var keep = new bool[points.Count / 2];
            keep[0] = keep[^1] = true;
            Keep(points, keep, 0, keep.Length - 1, off);
            if (keep.Count(kept => kept) <= Mark.MostPoints)
            {
                return [.. Enumerable.Range(0, keep.Length).Where(i => keep[i]).SelectMany(i => new[] { points[2 * i], points[2 * i + 1] })];
            }

            off *= 1.5f;
        }
    }

    private static void Keep(IReadOnlyList<float> points, bool[] keep, int from, int to, float off)
    {
        // A list instead of calls inside calls, because a line can have thousands of points.
        var parts = new Stack<(int From, int To)>([(from, to)]);
        while (parts.TryPop(out (int From, int To) part))
        {
            int farthest = -1;
            float most = off;
            for (int i = part.From + 1; i < part.To; i++)
            {
                float distance = Distance(points[2 * i], points[2 * i + 1], points[2 * part.From], points[2 * part.From + 1], points[2 * part.To], points[2 * part.To + 1]);
                if (distance > most)
                {
                    (most, farthest) = (distance, i);
                }
            }

            if (farthest > 0)
            {
                keep[farthest] = true;
                parts.Push((part.From, farthest));
                parts.Push((farthest, part.To));
            }
        }
    }
}

/// <summary>Everything drawn on the map of this raid: your own marks and those of your squad.</summary>
public sealed class MarkBook
{
    /// <summary>More would slow the game down.</summary>
    public const int Most = 150;

    private readonly List<Mark> _own = [];
    private readonly List<string> _added = [];

    public IReadOnlyList<Mark> Own => _own;

    public IReadOnlyList<Mark> Others { get; private set; } = [];

    /// <summary>Changes with everything that has to be drawn again.</summary>
    public int Version { get; private set; }

    /// <summary>Changes with your own marks.</summary>
    public int OwnVersion { get; private set; }

    /// <summary>Changes when the file of kept marks is out of date.</summary>
    public int KeptVersion { get; private set; }

    /// <returns>False when the map is full.</returns>
    public bool Add(MarkKind kind, int colour, float[] points, bool kept)
    {
        var mark = new Mark { Id = Guid.NewGuid().ToString("N")[..12], Kind = (int)kind, Colour = colour, Points = points, Kept = kept };
        if (_own.Count >= Most || !mark.IsValid)
        {
            return false;
        }

        _own.Add(mark);
        _added.Add(mark.Id);
        Changed(kept);
        return true;
    }

    /// <summary>Takes away the last mark that you drew in this raid.</summary>
    public void Undo()
    {
        while (_added.Count > 0)
        {
            string id = _added[^1];
            _added.RemoveAt(_added.Count - 1);
            if (_own.Find(mark => mark.Id == id) is { } last)
            {
                _own.Remove(last);
                Changed(last.Kept);
                return;
            }
        }
    }

    /// <summary>Takes away the nearest of your own marks.</summary>
    public bool Erase(float x, float z, float reach)
    {
        if (_own.MinBy(mark => mark.DistanceTo(x, z)) is not { } nearest || nearest.DistanceTo(x, z) > reach)
        {
            return false;
        }

        _own.Remove(nearest);
        Changed(nearest.Kept);
        return true;
    }

    public void ShowOthers(IEnumerable<Mark?>? marks)
    {
        Others = [.. (marks ?? []).OfType<Mark>().Where(mark => mark.IsValid)];
        Version++;
    }

    public string Save() => JsonSerializer.Serialize(_own.Where(mark => mark.Kept));

    public void Load(string text)
    {
        _own.AddRange((JsonSerializer.Deserialize<List<Mark?>>(text) ?? []).OfType<Mark>().Where(mark => mark.IsValid).Take(Most));
        _own.ForEach(mark => (mark.Kept, mark.By) = (true, null));
        Version++;
        OwnVersion++;
    }

    private void Changed(bool kept)
    {
        Version++;
        OwnVersion++;
        KeptVersion += kept ? 1 : 0;
    }
}

/// <summary>What a game asks the server: the marks of my squad, and here are mine if they changed.</summary>
public class ShareQuestion
{
    [JsonPropertyName("raid")]
    public string Raid { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>The state of the board that this game already has.</summary>
    [JsonPropertyName("version")]
    public long Version { get; set; }

    /// <summary>All marks of this player, or nothing when they did not change.</summary>
    [JsonPropertyName("marks")]
    public List<Mark>? Marks { get; set; }
}

public sealed class ShareAnswer
{
    [JsonPropertyName("version")]
    public long Version { get; set; }

    /// <summary>The server does not know the marks of this player, for example after a restart.</summary>
    [JsonPropertyName("sendAgain")]
    public bool SendAgain { get; set; }

    /// <summary>The marks of the others, or nothing when they did not change.</summary>
    [JsonPropertyName("marks")]
    public List<Mark>? Marks { get; set; }
}
