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
    public const string Version = "0.3.4";

    internal static MapInRaid? Map { get; private set; }

    public override void Load()
    {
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

        Map = new MapInRaid(settings, Path.Combine(Path.GetDirectoryName(typeof(PaperMapsPlugin).Assembly.Location)!, "maps"), Path.Combine(BepInEx.Paths.BepInExRootPath, "PaperMaps", "marks"), Log);
        ClassInjector.RegisterTypeInIl2Cpp<MapDriver>();
        AddComponent<MapDriver>();
        Log.LogInfo($"Paper Maps {Version} loaded.");
    }
}

/// <summary>Gives the map a call in every frame.</summary>
public sealed class MapDriver(IntPtr pointer) : MonoBehaviour(pointer)
{
    public void Update() => PaperMapsPlugin.Map?.EveryFrame();
}

internal sealed class Settings(ConfigFile config)
{
    // Plain keys, because a KeyboardShortcut does not react while other keys are held, such as those for running.
    public ConfigEntry<KeyCode> Key { get; } = config.Bind("Keys", "Map", KeyCode.M, "Tap: open or close the map. Tap twice: fill the screen.");

    public ConfigEntry<KeyCode> Closer { get; } = config.Bind("Keys", "Closer", KeyCode.PageUp, "Shows a smaller part of the map.");

    public ConfigEntry<KeyCode> Farther { get; } = config.Bind("Keys", "Farther", KeyCode.PageDown, "Shows a larger part of the map.");

    public ConfigEntry<bool> ShowYou { get; } = config.Bind("Map", "Show where you are", true, "Draws an arrow at your place. Off: a map like a real one.");

    public ConfigEntry<bool> Floors { get; } = config.Bind("Map", "Show the floor you are on", true, "Changes to the sheet of the floor inside buildings. Off: always the sheet from outside.");

    public ConfigEntry<NightColours> Night { get; } = config.Bind("Map", "Night colours", NightColours.AtNight, "A dark map that does not blind you. AtNight follows the clock of the raid.");

    public ConfigEntry<NightLamp> Lamp { get; } = config.Bind("Map", "Light at night", NightLamp.Torch, "Torch: a warm beam around you, on the large map it follows the mouse. RedTorch: the same in red, as soldiers use it. Moonlight: the whole map in dark blue.");

    public ConfigEntry<float> Width { get; } = config.Bind("Map", "Width at the side, %", 36f, new ConfigDescription("Part of the screen that the small map covers.", new AcceptableValueRange<float>(20, 60)));

    public ConfigEntry<float> Height { get; } = config.Bind("Map", "Height at the side, %", 86f, new ConfigDescription("Part of the screen that the small map covers.", new AcceptableValueRange<float>(25, 96)));

    public ConfigEntry<bool> Exits { get; } = config.Bind("Places", "Show your exits", true, "Green: open. Orange: needs something. Grey: closed.");

    public ConfigEntry<bool> Tasks { get; } = config.Bind("Places", "Show your tasks", true, "Places and things that your accepted tasks still need on this map.");

    public ConfigEntry<bool> Dangers { get; } = config.Bind("Places", "Show minefields and snipers", true, "Red pencil: hatched both ways where mines lie, one way where snipers shoot. Counts from the next raid.");

    public ConfigEntry<bool> Passages { get; } = config.Bind("Places", "Show ways to other maps", true, "Counts from the next raid.");

    public ConfigEntry<bool> Doors { get; } = config.Bind("Places", "Show doors for your keys", true, "Locked doors that a key you carry opens, when the map is close. Counts from the next raid.");

    public ConfigEntry<bool> Details { get; } = config.Bind("Places", "Show details when close", true, "Switches of exits, mounted guns and mines on wires. They stay hidden until you zoom in. Counts from the next raid.");

    public ConfigEntry<bool> Mouse { get; } = config.Bind("Drawing", "Draw on the full map", true, "While the map fills the screen, the mouse moves a pen on it instead of turning you. You can still walk.");

    public ConfigEntry<float> Speed { get; } = config.Bind("Drawing", "Speed of the pen", 1f, new ConfigDescription("How fast the mouse moves the pen.", new AcceptableValueRange<float>(0.2f, 4)));

    public ConfigEntry<bool> Share { get; } = config.Bind("Drawing", "Share marks with your squad", true, "In raids with Fika, you and your squad see what each of you draws. The server needs Paper Maps for that.");

    public ConfigEntry<float> Seconds { get; } = config.Bind("Map", "Seconds to slide in", 0.3f, new ConfigDescription("0 shows the map at once.", new AcceptableValueRange<float>(0, 1.5f)));
}
