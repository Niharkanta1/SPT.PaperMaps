namespace PaperMaps;

public enum PersonKind
{
    Friend,
    Enemy,
    Scav,
    Boss,

    /// <summary>Guards, cultists, raiders, rogues, Black Division and the like. They share the setting of the bosses.</summary>
    Elite,
}

/// <summary>Sorts everybody in the raid by what the settings call them. Free of game code.</summary>
public static class PersonKinds
{
    /// <summary>They belong to a boss by name, but fight like one themselves.</summary>
    private static readonly string[] AlsoBosses = ["followerBigPipe", "followerBirdEye", "sectantPriest"];
    private static readonly string[] Elites = ["follower", "sectant", "pmcBot", "exUsec", "blackDivision", "vsRF"];
    private static readonly string[] Scavs = ["assault", "assaultGroup", "marksman", "cursedAssault", "crazyAssaultEvent"];

    /// <summary>The gunner of the armoured car and characters that harm nobody.</summary>
    private static readonly string[] Nobody = ["shooterBTR", "gifter", "peaceful"];

    /// <param name="role">The game's name for a kind of bot, such as "bossKilla".</param>
    /// <param name="bot">False for a real player: with Fika, that is somebody you play with.</param>
    /// <returns>Null for somebody who never belongs on the map.</returns>
    public static PersonKind? Of(string? role, bool bot, bool inYourGroup, string? name)
    {
        if (!bot || inYourGroup)
        {
            // The headless client of Fika has a body in the raid that nobody plays.
            return !bot && name?.StartsWith("headless_", StringComparison.OrdinalIgnoreCase) == true ? null : PersonKind.Friend;
        }

        string kind = role ?? "";
        return Nobody.Any(start => kind.StartsWith(start, StringComparison.OrdinalIgnoreCase)) ? null
            : kind.StartsWith("boss", StringComparison.OrdinalIgnoreCase) || AlsoBosses.Contains(kind, StringComparer.OrdinalIgnoreCase) ? PersonKind.Boss
            : Elites.Any(start => kind.StartsWith(start, StringComparison.OrdinalIgnoreCase)) ? PersonKind.Elite
            : Scavs.Contains(kind, StringComparer.OrdinalIgnoreCase) ? PersonKind.Scav
            : PersonKind.Enemy;
    }

    /// <summary>For the sign on the map. The line above the map tells the whole name.</summary>
    public static string LastName(string name) => name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is [.., var last] ? last : "";

    /// <summary>The same colours as in Outrider 3D Replay, as red, green and blue. Guards have the colour of their bosses.</summary>
    public static int ColourOf(PersonKind? kind, string? role) => kind switch
    {
        PersonKind.Friend => 0x3fc77f,
        PersonKind.Boss when role?.StartsWith("sectant", StringComparison.OrdinalIgnoreCase) == true => 0x2fc4c4,
        PersonKind.Boss => 0xb57bee,
        PersonKind.Scav => 0xe0b13a,
        PersonKind.Elite when role?.StartsWith("follower", StringComparison.OrdinalIgnoreCase) == true => 0xb57bee,
        PersonKind.Elite when role?.StartsWith("sectant", StringComparison.OrdinalIgnoreCase) == true => 0x2fc4c4,
        PersonKind.Elite => 0xf08fc0,
        PersonKind.Enemy when string.Equals(role, "pmcUSEC", StringComparison.OrdinalIgnoreCase) => 0x4a9cf0,
        PersonKind.Enemy when string.Equals(role, "pmcBEAR", StringComparison.OrdinalIgnoreCase) => 0xe5534b,
        _ => 0xcfcfcf,
    };
}
