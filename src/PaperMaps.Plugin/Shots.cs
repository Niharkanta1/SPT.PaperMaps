using Comfort.Common;
using EFT;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace PaperMaps;

/// <summary>A shot on the map.</summary>
/// <param name="Yaw">Where it went, clockwise from north, in degrees.</param>
/// <param name="Reach">Metres to what it would hit, seen from above.</param>
internal readonly record struct Shot(Vector3 Gun, float Yaw, float Reach, int Colour, float Time);

/// <summary>
/// Hears shots the way bots hear them. Only yours and those of people whom the map shows: a line would give away everybody else.
/// </summary>
internal sealed class Shots(People people, Settings settings, Action<string> warn)
{
    /// <summary>Seconds that a line takes to fade.</summary>
    public const float Stay = 2;
    private const float Farthest = 300;
    private const float LookEvery = 0.5f;

    /// <summary>A burst becomes a few lines.</summary>
    private const float SameBurst = 0.15f;
    private const int Most = 40;
    private readonly List<Shot> _shots = [];
    private readonly Dictionary<int, float> _last = [];
    private GlobalEventDispatcher? _sounds;
    private GlobalEventDispatcher.SoundDelegate? _listener;
    private float _nextLook;
    private bool _open;
    private bool _warned;

    /// <summary>Call in every frame. The game makes a new source of sounds for each raid.</summary>
    /// <param name="open">Whether the map can be seen. Shots before that are not kept.</param>
    public void Watch(bool open, float now)
    {
        _open = open && settings.Shots.Value;
        if (now < _nextLook)
        {
            return;
        }

        _nextLook = now + LookEvery;
        if (!Singleton<GlobalEventDispatcher>.Instantiated || Singleton<GlobalEventDispatcher>.Instance is not { } sounds || _sounds?.Pointer == sounds.Pointer)
        {
            return;
        }

        _listener ??= DelegateSupport.ConvertDelegate<GlobalEventDispatcher.SoundDelegate>(new Action<IPlayer, Vector3, float, AISoundType>(OnSound));
        _sounds = sounds;
        _sounds.add_OnSoundPlayed(_listener);
    }

    /// <summary>The shots of the last moments.</summary>
    public IReadOnlyList<Shot> Read(float now)
    {
        _shots.RemoveAll(shot => now - shot.Time >= Stay);
        return _shots;
    }

    public void Close()
    {
        _open = false;
        if (_listener is not null && _sounds is not null && Singleton<GlobalEventDispatcher>.Instantiated && Singleton<GlobalEventDispatcher>.Instance.Pointer == _sounds.Pointer)
        {
            _sounds.remove_OnSoundPlayed(_listener);
        }

        (_sounds, _listener) = (null, null);
        _shots.Clear();
    }

    /// <summary>Called by the game, so no exception may leave it.</summary>
    private void OnSound(IPlayer source, Vector3 place, float power, AISoundType type)
    {
        if (!_open || type == AISoundType.step)
        {
            return;
        }

        try
        {
            if (source?.TryCast<Player>() is not { } shooter || shooter == null)
            {
                return;
            }

            int id = shooter.Id;
            float now = Time.unscaledTime;
            if ((shooter.IsYourPlayer ? PersonKinds.ColourOf(PersonKind.Friend, null) : people.ShownColour(id)) is not { } colour || (_last.TryGetValue(id, out float last) && now - last < SameBurst))
            {
                return;
            }

            _last[id] = now;
            Vector3 gun = shooter.PlayerBones is { } bones && bones.WeaponRoot is { } root ? root.position : place + Vector3.up * 1.3f, way = shooter.LookDirection.normalized;
            float reach = Physics.Raycast(gun + way * .5f, way, out RaycastHit wall, Farthest, LayersMaskController.HighPolyWithTerrainMask.value) ? wall.distance + .5f : Farthest;
            if (_shots.Count >= Most)
            {
                _shots.RemoveAt(0);
            }

            _shots.Add(new Shot(gun, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, reach * new Vector2(way.x, way.z).magnitude, colour, now));
        }
        catch (Exception error)
        {
            if (!_warned)
            {
                _warned = true;
                warn($"Not every shot is on the map: {error.Message}");
            }
        }
    }
}
