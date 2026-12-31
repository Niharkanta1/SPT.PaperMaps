using Comfort.Common;
using CommonAssets.Scripts.Game;
using EFT;
using EFT.Interactive;
using EFT.Quests;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace PaperMaps;

internal enum ExitState
{
    Open,
    NeedsSomething,
    Closed,
}

/// <param name="Name">What stands beside it on the map.</param>
/// <param name="Detail">What stands below the map when the pen points at it.</param>
internal sealed record Place(IconKind Icon, string Name, string Detail, Vector3 At, ExitState State = ExitState.Open)
{
    /// <summary>Only shown when the map is close.</summary>
    public bool Small { get; init; }

    /// <summary>For bodies: the colour of whoever died, see <see cref="PersonKinds.ColourOf"/>.</summary>
    public int Colour { get; init; }
}

/// <summary>Reads your exits and the places of your tasks. It only reads.</summary>
internal sealed class Places(Action<string> warn)
{
    private Dictionary<string, Vector3>? _zones;
    private bool _exitsFail;
    private bool _tasksFail;

    /// <summary>A failure in one kind leaves the other on the map.</summary>
    public List<Place> Read(GameWorld world, Player you, bool exits, bool tasks)
    {
        var found = new List<Place>();
        if (exits && !_exitsFail)
        {
            try
            {
                AddExits(world, you, found);
            }
            catch (Exception error)
            {
                _exitsFail = true;
                warn($"Exits cannot be shown in this raid: {error}");
            }
        }

        if (tasks && !_tasksFail)
        {
            try
            {
                AddTasks(world, you, found);
            }
            catch (Exception error)
            {
                _tasksFail = true;
                warn($"Tasks cannot be shown in this raid: {error}");
            }
        }

        return found;
    }

    private static void AddExits(GameWorld world, Player you, List<Place> found)
    {
        if (world.ExfiltrationController is not { } controller)
        {
            return;
        }

        var all = new List<ExfiltrationPoint>();
        if (you.Side == EPlayerSide.Savage)
        {
            for (int i = 0; i < (controller.ScavExfiltrationPoints?.Length ?? 0); i++)
            {
                all.Add(controller.ScavExfiltrationPoints![i]);
            }
        }
        else
        {
            for (int i = 0; i < (controller.ExfiltrationPoints?.Length ?? 0); i++)
            {
                all.Add(controller.ExfiltrationPoints![i]);
            }
        }

        foreach (ExfiltrationPoint exit in all)
        {
            // Only those that the game gives to you, as in its own list of exits.
            if (exit == null || exit.Settings is not { } settings || !exit.InfiltrationMatch(you))
            {
                continue;
            }

            ExitState state = exit.Status switch
            {
                EExfiltrationStatus.RegularMode or EExfiltrationStatus.Countdown => ExitState.Open,
                EExfiltrationStatus.UncompleteRequirements or EExfiltrationStatus.AwaitsManualActivation or EExfiltrationStatus.Pending => ExitState.NeedsSomething,
                _ => ExitState.Closed,
            };
            string detail = state switch { ExitState.Open => Words.Get("Exit, open"), ExitState.Closed => Words.Get("Exit, closed now"), _ => Words.Get("Exit, needs something") };
            if (state == ExitState.NeedsSomething && exit.GetTips(you.ProfileId) is { Length: > 0 } tips)
            {
                detail += ": " + string.Join(", ", tips.Where(tip => !string.IsNullOrWhiteSpace(tip)));
            }

            found.Add(new Place(IconKind.Exit, settings.Name is { Length: > 0 } name ? Text(name) : Words.Get("Exit"), detail, exit.transform.position, state));
        }
    }

    private void AddTasks(GameWorld world, Player you, List<Place> found)
    {
        if (you.QuestController?.Quests is not { } quests)
        {
            return;
        }

        _zones ??= FindZones();
        for (int i = 0; i < quests.Count; i++)
        {
            Quest quest = quests[i];
            if (quest is null || quest.QuestStatus != EQuestStatus.Started || quest.ProgressCheckers is not { } checkers)
            {
                continue;
            }

            string name = quest.Template?.Name is { Length: > 0 } title ? Text(title) : Words.Get("Task");
            foreach (var pair in checkers)
            {
                if (pair.Key is not { } condition || quest.CompletedConditions.Contains(condition) || quest.IsConditionDone(condition))
                {
                    continue;
                }

                string id = condition.id.ToString(), text = Text(id);
                Add(world, condition, name, text == id ? "" : text, found, 0);
            }
        }
    }

    private void Add(GameWorld world, Condition condition, string task, string text, List<Place> found, int depth)
    {
        if (condition.TryCast<ConditionZone>() is { } zone)
        {
            AddZones(zone.zoneIds, task, text, found);
        }
        else if (condition.TryCast<ConditionInZone>() is { } inside)
        {
            AddZones(inside.zoneIds, task, text, found);
        }
        else if (condition.TryCast<ConditionVisitPlace>() is { target: { Length: > 0 } target })
        {
            AddZone(target, task, text, found);
        }
        else if (condition.TryCast<ConditionFindItem>() is { } item)
        {
            AddItems(world, item.target, task, text, found);
        }
        else if (depth < 3 && condition.TryCast<ConditionCounterCreator>()?.Conditions is { } parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] is { } part)
                {
                    Add(world, part, task, text, found, depth + 1);
                }
            }
        }
    }

    private void AddZones(Il2CppStringArray? ids, string task, string text, List<Place> found)
    {
        for (int i = 0; i < (ids?.Length ?? 0); i++)
        {
            AddZone(ids![i], task, text, found);
        }
    }

    private void AddZone(string? id, string task, string text, List<Place> found)
    {
        if (id is { Length: > 0 } && _zones!.TryGetValue(id, out Vector3 at))
        {
            Put(new Place(IconKind.Task, task, text, at), found);
        }
    }

    private static void AddItems(GameWorld world, Il2CppStringArray? kinds, string task, string text, List<Place> found)
    {
        if (kinds is null || world.QuestItemsList is not { } items)
        {
            return;
        }

        foreach (LootItem item in items)
        {
            if (item != null && item.TemplateId is { } kind && kinds.Contains(kind))
            {
                Put(new Place(IconKind.Task, task, text, item.transform.position), found);
            }
        }
    }

    /// <summary>A task can name the same place in several of its steps.</summary>
    private static void Put(Place place, List<Place> found)
    {
        if (!found.Exists(other => other.Name == place.Name && other.Detail == place.Detail && (other.At - place.At).sqrMagnitude < 25))
        {
            found.Add(place);
        }
    }

    /// <summary>Searches the whole scene, so it runs once in a raid.</summary>
    private static Dictionary<string, Vector3> FindZones()
    {
        var zones = new Dictionary<string, Vector3>();
        foreach (UnityEngine.Object thing in UnityEngine.Object.FindObjectsByType(Il2CppType.Of<TriggerWithId>(), FindObjectsSortMode.None))
        {
            if (thing != null && thing.TryCast<TriggerWithId>() is { Id: { Length: > 0 } id } trigger)
            {
                Collider area = trigger.GetComponent<Collider>();
                zones.TryAdd(id, area != null ? area.bounds.center : trigger.transform.position);
            }
        }

        return zones;
    }

    public static string Text(string id) => LocalizationExtensions.Localized(id, (string)null!) is { Length: > 0 } known ? known : id;
}
