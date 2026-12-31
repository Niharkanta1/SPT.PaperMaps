using EFT;
using EFT.SynchronizableObjects;
using UnityEngine;

namespace PaperMaps;

/// <summary>Somebody alive on the map.</summary>
internal readonly record struct Person(int Id, PersonKind Kind, int Colour, string Name, Vector3 At, float Yaw)
{
    /// <summary>Set for the BTR and the train, which move on the map like people.</summary>
    public IconKind? Sign { get; init; }

    /// <summary>What stands beside such a sign.</summary>
    public string? Label { get; init; }

    /// <summary>What stands above the map when the pen points at such a sign.</summary>
    public string? Detail { get; init; }

    /// <summary>Not there yet.</summary>
    public bool Faint { get; init; }
}

/// <summary>Knows who is alive and where, who died and by whom, and where airdrops are. It only reads.</summary>
internal sealed class People(Settings settings)
{
    private const float LookEvery = 0.5f;
    private readonly Dictionary<int, Seen> _alive = [];
    private readonly List<Body> _bodies = [];
    private readonly HashSet<int> _here = [];
    private float _nextLook;

    /// <summary>Call in every frame, also while the map is closed: later nobody can tell who killed a body.</summary>
    public void Watch(GameWorld world, Player you, float now)
    {
        if (now < _nextLook || world.AllAlivePlayersList is not { } players)
        {
            return;
        }

        _nextLook = now + LookEvery;
        _here.Clear();
        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player == null || player.IsYourPlayer || player.HealthController is not { IsAlive: true })
            {
                continue;
            }

            int id = player.Id;
            _here.Add(id);
            if (!_alive.TryGetValue(id, out Seen? seen))
            {
                string name = player.Profile?.CorrectedNickname ?? "";
                bool friend = player.GroupId is { Length: > 0 } group && group == you.GroupId;

                // For somebody who joined a raid of Fika the game does not call the bots bots. Real players are all in your group.
                bool bot = player.IsAI || !friend;
                string? role = player.Profile?.Info?.Settings?.Role.ToString();
                PersonKind? kind = PersonKinds.Of(role, bot, friend, name);
                _alive.Add(id, seen = new Seen(player, kind, PersonKinds.ColourOf(kind, role), name));
            }

            seen.At = player.Position;
        }

        foreach ((int id, Seen seen) in _alive.Where(pair => !_here.Contains(pair.Key)).ToArray())
        {
            _alive.Remove(id);

            // Somebody who left alive has no body.
            Player player = seen.Player;
            if (player == null || player.HealthController is { IsAlive: true })
            {
                continue;
            }

            bool own = player.LastAggressor is { } killer && killer.ProfileId == you.ProfileId;
            _bodies.Add(new Body(seen.Colour, seen.Name, player.Transform is { } place ? place.position : seen.At, own));
        }
    }

    /// <summary>Everybody alive whom the settings allow on the map, where they are now.</summary>
    public List<Person> Read()
    {
        var found = new List<Person>();
        if (!settings.Friends.Value && !settings.Enemies.Value && !settings.Scavs.Value && !settings.Bosses.Value)
        {
            return found;
        }

        foreach ((int id, Seen seen) in _alive)
        {
            if (seen.Kind is { } kind && IsWanted(kind) && seen.Player != null)
            {
                found.Add(new Person(id, kind, seen.Colour, seen.Name, seen.Player.Position, seen.Player.Rotation.x));
            }
        }

        return found;
    }

    /// <summary>The colour of somebody alive, or null when the settings keep them off the map.</summary>
    public int? ShownColour(int id) => _alive.TryGetValue(id, out Seen? seen) && seen.Kind is { } kind && IsWanted(kind) ? seen.Colour : null;

    /// <summary>Bodies and airdrops, which stay where they are.</summary>
    public void AddTo(List<Place> found, GameWorld world)
    {
        foreach (Body body in _bodies)
        {
            if (body.Own ? settings.OwnKills.Value : settings.Bodies.Value)
            {
                string kind = body.Own ? Words.Get("Your kill") : Words.Get("Dead body");
                found.Add(new Place(body.Own ? IconKind.OwnKill : IconKind.Body, body.Name.Length > 0 ? body.Name : kind, body.Name.Length > 0 ? kind : "", body.At) { Colour = body.Colour });
            }
        }

        if (settings.Airdrops.Value && world.SynchronizableObjectLogicProcessor is { } objects)
        {
            AddAirdrops(objects._activeSynchronizableObjects, found);
            AddAirdrops(objects._staticSynchronizableObjects, found);
        }
    }

    public static string NameOf(PersonKind kind) => kind switch
    {
        PersonKind.Friend => Words.Get("Teammate"),
        PersonKind.Boss => Words.Get("Boss"),
        PersonKind.Elite => Words.Get("Elite"),
        PersonKind.Scav => Words.Get("Scav"),
        _ => Words.Get("Enemy"),
    };

    private bool IsWanted(PersonKind kind) => kind switch
    {
        PersonKind.Friend => settings.Friends.Value,
        PersonKind.Boss or PersonKind.Elite => settings.Bosses.Value,
        PersonKind.Scav => settings.Scavs.Value,
        _ => settings.Enemies.Value,
    };

    private static void AddAirdrops(Il2CppSystem.Collections.Generic.List<SynchronizableObject>? things, List<Place> found)
    {
        for (int i = 0; i < (things?.Count ?? 0); i++)
        {
            SynchronizableObject thing = things![i];
            if (thing == null || thing.Type != SynchronizableObjectType.AirDrop || !thing.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector3 at = thing.transform.position;
            if (!found.Exists(other => other.Icon == IconKind.Airdrop && (other.At - at).sqrMagnitude < 4))
            {
                found.Add(new Place(IconKind.Airdrop, Words.Get("Airdrop"), "", at));
            }
        }
    }

    private sealed record Seen(Player Player, PersonKind? Kind, int Colour, string Name)
    {
        public Vector3 At { get; set; }
    }

    private sealed record Body(int Colour, string Name, Vector3 At, bool Own);
}
