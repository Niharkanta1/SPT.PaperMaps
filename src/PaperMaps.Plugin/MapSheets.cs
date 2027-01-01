using System.Text.Json;

namespace PaperMaps;

/// <param name="Floor">Height of the floor it shows, or null for the sheet with the roofs.</param>
public sealed record Sheet(string File, float? Floor = null);

/// <summary>A part of a sheet: middle and size in metres.</summary>
public readonly record struct MapWindow(float X, float Z, float Width, float Height);

/// <summary>
/// The sheets of one map. North is at the top of a sheet, but the axes of the game do not follow its compass. So there are two kinds of
/// places: X and Z of the game, and metres to the right and up on the sheet. Everything that is drawn needs the second kind.
/// </summary>
/// <param name="MinX">The left edge, in metres on the sheet. MinZ is the lower edge.</param>
/// <param name="Stacks">Where buildings have several floors: number of the cell along X and Z, then the heights of the floors there. These are places of the game.</param>
/// <param name="North">Where the compass of the game has its north, in degrees clockwise from +Z: 0, 90, 180 or 270.</param>
public sealed record MapSheets(string Map, float MinX, float MinZ, float Width, float Height, List<Sheet> Images, List<float[]>? Stacks = null, float StackCell = 0, int North = 0)
{
    /// <summary>Somebody this far below the lowest floor is still shown on it.</summary>
    private const float BelowLowest = 2.5f;

    /// <summary>Metres above a floor that still belong to it when no floor of the same building follows.</summary>
    private const float AboveFloor = 3.5f;
    private const float HighestStorey = 6.5f;
    private const float SheetReach = 1.5f;
    private Dictionary<(int X, int Z), float[]>? _stacks;
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Variants of one place share their sheets.</summary>
    public static string FolderOf(string map)
    {
        map = map.ToLowerInvariant();
        foreach (string ending in new[] { "_high", "_start", "_day", "_night" })
        {
            if (map.EndsWith(ending, StringComparison.Ordinal))
            {
                map = map[..^ending.Length];
                break;
            }
        }

        return string.Concat(map.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_'));
    }

    /// <returns>Null when there is no map of this place.</returns>
    public static MapSheets? Load(string folder)
    {
        string file = Path.Combine(folder, "map.json");
        return File.Exists(file) && JsonSerializer.Deserialize<MapSheets>(File.ReadAllText(file), Options) is { Width: > 0, Height: > 0, Images.Count: > 0 } sheets ? sheets : null;
    }

    /// <summary>From X and Z of the game to metres on the sheet.</summary>
    public (float X, float Z) OnSheet(float x, float z) => North switch { 90 => (-z, x), 180 => (-x, -z), 270 => (z, -x), _ => (x, z) };

    /// <summary>From metres on the sheet to X and Z of the game.</summary>
    public (float X, float Z) InWorld(float x, float z) => North switch { 90 => (z, -x), 180 => (-x, -z), 270 => (-z, x), _ => (x, z) };

    /// <summary>Degrees clockwise from the top of the sheet, for a direction of the game.</summary>
    public float Heading(float yaw) => yaw - North;

    /// <returns>The name where it stands on the sheet. Streets keep their direction but are never upside down; all other names are level.</returns>
    public PlaceName OnSheet(PlaceName name)
    {
        (float x, float z) = OnSheet(name.X, name.Z);
        if (!name.Street)
        {
            return name with { X = x, Z = z };
        }

        float turn = (((name.Turn + North) % 180) + 180) % 180;
        return name with { X = x, Z = z, Turn = turn > 90 ? turn - 180 : turn };
    }

    /// <param name="x">X of the game, like <paramref name="z"/>.</param>
    /// <returns>The number of the sheet for somebody at this place.</returns>
    public int Best(float x, float z, float height, bool underRoof)
    {
        int outside = Math.Max(0, Images.FindIndex(sheet => sheet.Floor is null));
        float[] sheets = [.. Images.Select(sheet => sheet.Floor).OfType<float>().Order()];
        if (!underRoof || sheets.Length == 0)
        {
            return outside;
        }

        float? floor;
        if (Stacks is null)
        {
            floor = Own(sheets, height);
        }
        else
        {
            // Each building has its own floors. In houses with a single one, the height itself has to do.
            floor = StackAt(x, z) is { } floors ? Own(floors, height) : height;
        }

        if (floor is not { } wanted)
        {
            return outside;
        }

        float best = sheets.MinBy(sheet => Math.Abs(sheet - wanted));
        return Math.Abs(best - wanted) < SheetReach ? Images.FindIndex(sheet => sheet.Floor == best) : outside;
    }

    private float[]? StackAt(float x, float z)
    {
        _stacks ??= Stacks!.ToDictionary(stack => ((int)stack[0], (int)stack[1]), stack => stack[2..]);
        return _stacks.GetValueOrDefault(((int)MathF.Floor(x / StackCell), (int)MathF.Floor(z / StackCell)));
    }

    /// <returns>The floor that somebody at this height is on, or null above and below all of them.</returns>
    private static float? Own(float[] floors, float height)
    {
        if (height < floors[0] - BelowLowest)
        {
            return null;
        }

        // Crates and rubble belong to the floor they stand on, so the next one begins only just below its height.
        int own = 0;
        while (own + 1 < floors.Length && height >= floors[own + 1] - Margin(floors[own], floors[own + 1]))
        {
            own++;
        }

        bool storeyAbove = own + 1 < floors.Length && floors[own + 1] - floors[own] <= HighestStorey;
        return storeyAbove || height - floors[own] <= AboveFloor ? floors[own] : null;
    }

    /// <summary>Metres below a floor where it begins. Floors are not quite level, which matters more where storeys are low. After a wide gap another building begins.</summary>
    private static float Margin(float lower, float upper) => (upper - lower) switch { > HighestStorey => BelowLowest, < 3.3f => 1, _ => 0.8f };

    /// <summary>What fits into a frame around a place on the sheet, without looking over its edge.</summary>
    /// <param name="ratio">Width of the frame divided by its height.</param>
    /// <param name="metres">How much of the world the height of the frame shows.</param>
    public MapWindow Around(float x, float z, float ratio, float metres)
    {
        float wide = Math.Min(metres * ratio, Width), high = Math.Min(metres, Height);
        return new MapWindow(
            Between(x, MinX + wide / 2, MinX + Width - wide / 2),
            Between(z, MinZ + high / 2, MinZ + Height - high / 2), wide, high);
    }

    /// <summary>With the whole sheet in view both ends are the same place, and rounding can put them in the wrong order.</summary>
    private static float Between(float value, float from, float to) => from >= to ? (from + to) / 2 : Math.Clamp(value, from, to);

    /// <summary>The height in metres at which the whole sheet fits into a frame.</summary>
    public float Whole(float ratio) => Math.Max(Height, Width / ratio);
}
