using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace PaperMaps;

/// <summary>A paper map in the raid. It changes the game only while the map fills the screen: then the mouse belongs to the map.</summary>
[BepInPlugin("com.deadwolf.papermaps", "DeadW0Lf-PaperMaps", Version)]
public sealed class PaperMapsPlugin : BasePlugin
{
    public const string Version = "1.0.1";

    internal static MapInRaid? Map { get; private set; }

    public override void Load()
    {
        KeepOldName();
        var settings = new Settings(Config);
        try
        {
            Controls.Install(new Harmony("com.deadwolf.papermaps"));
            Controls.Ready = true;
        }
        catch (Exception error)
        {
            Log.LogError($"Drawing is off, because the mouse cannot be held on the map: {error}");
        }

        string own = Path.GetDirectoryName(typeof(PaperMapsPlugin).Assembly.Location)!;
        Map = new MapInRaid(settings, Path.Combine(own, "maps"), Path.Combine(own, "labels"), Path.Combine(own, "languages"), Path.Combine(BepInEx.Paths.BepInExRootPath, "PaperMaps", "marks"), Log);
        ClassInjector.RegisterTypeInIl2Cpp<MapDriver>();
        AddComponent<MapDriver>();
        Log.LogInfo($"Paper Maps {Version} loaded.");
    }

    /// <summary>1.0.0 wrote this setting in British spelling. What the player chose there stays.</summary>
    private void KeepOldName()
    {
        try
        {
            if (File.Exists(Config.ConfigFilePath) && File.ReadAllText(Config.ConfigFilePath) is var text && text.Contains("\nNight colours = ", StringComparison.Ordinal))
            {
                File.WriteAllText(Config.ConfigFilePath, text.Replace("\nNight colours = ", "\nNight colors = ", StringComparison.Ordinal));
                Config.Reload();
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.LogWarning($"The setting for night colors is back to its default: {error.Message}");
        }
    }
}

/// <summary>Gives the map a call in every frame.</summary>
public sealed class MapDriver(IntPtr pointer) : MonoBehaviour(pointer)
{
    public void Update() => PaperMapsPlugin.Map?.EveryFrame();
}

/// <summary>Which language the map speaks.</summary>
internal enum MapLanguage
{
    LikeTheGame,
    English,
}

internal sealed class Settings(ConfigFile config)
{
    // Plain keys, because a KeyboardShortcut does not react while other keys are held, such as those for running.
    public ConfigEntry<KeyCode> Key { get; } = config.Bind("Keys", "Map", KeyCode.M, "Tap: open or close the map. Tap twice: fill the screen.");

    public ConfigEntry<KeyCode> Closer { get; } = config.Bind("Keys", "Closer", KeyCode.PageUp, "Shows a smaller part of the map.");

    public ConfigEntry<KeyCode> Farther { get; } = config.Bind("Keys", "Farther", KeyCode.PageDown, "Shows a larger part of the map.");

    public ConfigEntry<MapLanguage> Language { get; } = config.Bind("Map", "Language", MapLanguage.LikeTheGame, "LikeTheGame: names and texts on the map follow the language of the game. English: always English. Counts from the next raid.");

    public ConfigEntry<bool> ShowYou { get; } = config.Bind("Map", "Show where you are", true, "Draws an arrow at your place. Off: a map like a real one.");

    public ConfigEntry<bool> Floors { get; } = config.Bind("Map", "Show the floor you are on", true, "Changes to the sheet of the floor inside buildings. Off: always the sheet from outside.");

    public ConfigEntry<NightColours> Night { get; } = config.Bind("Map", "Night colors", NightColours.AtNight, "A dark map that does not blind you. AtNight follows the clock of the raid.");

    public ConfigEntry<NightLamp> Lamp { get; } = config.Bind("Map", "Light at night", NightLamp.Torch, "Torch: a warm beam around you, on the large map it follows the mouse. RedTorch: the same in red, as soldiers use it. Moonlight: the whole map in dark blue.");

    public ConfigEntry<float> Width { get; } = config.Bind("Map", "Width at the side, %", 36f, new ConfigDescription("Part of the screen that the small map covers.", new AcceptableValueRange<float>(20, 60)));

    public ConfigEntry<float> Height { get; } = config.Bind("Map", "Height at the side, %", 86f, new ConfigDescription("Part of the screen that the small map covers.", new AcceptableValueRange<float>(25, 96)));

    public ConfigEntry<bool> Names { get; } = config.Bind("Places", "Show place names", true, "Names of buildings, streets and landmarks. Smaller places get their name when you zoom in.");

    public ConfigEntry<bool> Exits { get; } = config.Bind("Places", "Show your exits", true, "Green: open. Orange: needs something. Gray: closed.");

    public ConfigEntry<bool> Tasks { get; } = config.Bind("Places", "Show your tasks", true, "Places and things that your accepted tasks still need on this map.");

    public ConfigEntry<bool> Directions { get; } = config.Bind("Places", "Point to exits and tasks", true, "Open exits and task places outside the shown part of the map stand at its edge, with an arrow and the distance. No distance when your own place is not shown.");

    public ConfigEntry<bool> Dangers { get; } = config.Bind("Places", "Show minefields and snipers", true, "Red pencil: hatched both ways where mines lie, one way where snipers shoot. Counts from the next raid.");

    public ConfigEntry<bool> Passages { get; } = config.Bind("Places", "Show ways to other maps", true, "Counts from the next raid.");

    public ConfigEntry<bool> Doors { get; } = config.Bind("Places", "Show doors for your keys", true, "Locked doors that a key you carry opens, when the map is close. Counts from the next raid.");

    public ConfigEntry<bool> Details { get; } = config.Bind("Places", "Show details when close", true, "Switches of exits, mounted guns and mines on wires. They stay hidden until you zoom in. Counts from the next raid.");

    public ConfigEntry<bool> OwnKills { get; } = config.Bind("Places", "Show your kills", true, "Bodies of those you killed.");

    public ConfigEntry<bool> Bodies { get; } = config.Bind("Places", "Show other bodies", false, "Bodies of those who died by somebody else.");

    public ConfigEntry<bool> Airdrops { get; } = config.Bind("Places", "Show airdrops", true, "Where airdrops come down and lie.");

    public ConfigEntry<bool> Vehicles { get; } = config.Bind("Places", "Show BTR and armored train", true, "Where the BTR drives and, when the map is close, where it stops. When the armored train arrives and leaves, and where it is.");

    public ConfigEntry<bool> Friends { get; } = config.Bind("People", "Show friendly players", true, "In raids with Fika: the other players, with their name and direction.");

    public ConfigEntry<bool> Enemies { get; } = config.Bind("People", "Show enemies", false, "Where PMCs are, live. Makes raids much easier.");

    public ConfigEntry<bool> Bosses { get; } = config.Bind("People", "Show bosses", false, "Where bosses, their guards, cultists, raiders, rogues, Black Division and other elites are, live. Makes raids much easier.");

    public ConfigEntry<bool> Scavs { get; } = config.Bind("People", "Show scavs", false, "Where scavs are, live. Makes raids much easier.");

    public ConfigEntry<bool> Shots { get; } = config.Bind("People", "Show shots", true, "A thin line for each of your shots and those of everybody whom the map shows, from the gun to the first wall.");

    public ConfigEntry<bool> Mouse { get; } = config.Bind("Drawing", "Draw on the full map", true, "While the map fills the screen, the mouse moves a pen on it instead of turning you. You can still walk.");

    public ConfigEntry<float> Speed { get; } = config.Bind("Drawing", "Speed of the pen", 1f, new ConfigDescription("How fast the mouse moves the pen.", new AcceptableValueRange<float>(0.2f, 4)));

    public ConfigEntry<bool> Share { get; } = config.Bind("Drawing", "Share marks with your squad", true, "In raids with Fika, you and your squad see what each of you draws. The server needs Paper Maps for that.");

    public ConfigEntry<float> Seconds { get; } = config.Bind("Map", "Seconds to slide in", 0.3f, new ConfigDescription("0 shows the map at once.", new AcceptableValueRange<float>(0, 1.5f)));
}
