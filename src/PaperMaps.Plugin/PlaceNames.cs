using System.Text.Json;

namespace PaperMaps;

/// <summary>The name of a place on the map.</summary>
/// <param name="Size">1 shows always, 2 when the map is closer, 3 only close up.</param>
/// <param name="Floor">Height of the floor it belongs to, or null when it counts on every sheet.</param>
/// <param name="Roof">A place on a floor that is also named on the sheet from outside.</param>
/// <param name="Turn">Degrees against the clock, for streets.</param>
/// <param name="Drawn">The sheets of this mod already have this name in ink.</param>
public sealed record PlaceName(string Name, float X, float Z, int Size = 2, float? Floor = null, bool Roof = false, float Turn = 0, bool Street = false, bool Drawn = false)
{
    private const float FloorReach = 1.5f;

    public bool IsOn(float? sheet) => Floor is not { } own || (sheet is { } floor ? Math.Abs(floor - own) < FloorReach : Roof);
}

/// <summary>Which names of a map show, so that they never cover each other.</summary>
public static class PlaceNames
{
    /// <summary>Metres per unit of the screen, below which the names of size 2 and 3 show.</summary>
    private const float MiddleBelow = 1.1f;
    private const float SmallBelow = 0.5f;

    /// <summary>Free units between two names.</summary>
    private const float Gap = 4;
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <returns>The names that the sheets do not have yet, the most important ones first. Empty when there is no file.</returns>
    public static List<PlaceName> Load(string file) =>
        !File.Exists(file) ? [] : [.. (JsonSerializer.Deserialize<NameFile>(File.ReadAllText(file), Options)?.Labels ?? []).Where(name => !name.Drawn && name.Name is { Length: > 0 }).OrderBy(name => name.Size)];

    /// <param name="rooms">Width and height of each name in units of the screen, in the same order.</param>
    /// <param name="metresPerUnit">How far away the map is.</param>
    public static bool[] Choose(IReadOnlyList<PlaceName> names, IReadOnlyList<(float Wide, float High)> rooms, float metresPerUnit)
    {
        var shown = new bool[names.Count];
        var taken = new List<(float X, float Z, float Wide, float High)>();
        for (int i = 0; i < names.Count; i++)
        {
            PlaceName name = names[i];
            if (name.Size >= 2 && metresPerUnit >= (name.Size == 2 ? MiddleBelow : SmallBelow))
            {
                continue;
            }

            // The upright box around a turned name.
            (float sin, float cos) = MathF.SinCos(name.Turn * MathF.PI / 180);
            (sin, cos) = (MathF.Abs(sin), MathF.Abs(cos));
            (float x, float z) = (name.X / metresPerUnit, name.Z / metresPerUnit);
            (float wide, float high) = (rooms[i].Wide * cos + rooms[i].High * sin, rooms[i].Wide * sin + rooms[i].High * cos);
            if (taken.Exists(other => Math.Abs(other.X - x) < (other.Wide + wide) / 2 + Gap && Math.Abs(other.Z - z) < (other.High + high) / 2 + Gap))
            {
                continue;
            }

            taken.Add((x, z, wide, high));
            shown[i] = true;
        }

        return shown;
    }

    private sealed record NameFile(List<PlaceName>? Labels);
}
