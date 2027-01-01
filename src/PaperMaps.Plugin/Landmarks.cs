using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace PaperMaps;

/// <summary>What never moves on a map: dangerous ground, ways to other maps, locked doors, switches of exits, mounted guns and mines on wires.</summary>
internal sealed class Landmarks(MapSheets sheets, Settings settings, Action<string> warn)
{
    /// <summary>Metres. Mines on wires stand in rows and groups.</summary>
    private const float MinesTogether = 30;
    private const float ReadKeysEvery = 9;

    private readonly List<DangerArea> _areas = [];
    private readonly List<Place> _fixed = [];
    private readonly List<(WorldInteractiveObject Door, string Key, Vector3 At)> _doors = [];
    private readonly HashSet<string> _keys = [];
    private readonly Il2CppSystem.Collections.Generic.List<Item> _items = new();
    private Task<DangerSheet>? _drawing;
    private float _nextKeys;
    private int _step;

    /// <summary>The hatched ground, once, when it is ready.</summary>
    public DangerSheet? Ready { get; private set; }

    /// <summary>Each kind searches the whole scene, so there is one per frame. A failure in one leaves the others.</summary>
    public void Step()
    {
        if (_step < 6)
        {
            try
            {
                Read(_step++);
            }
            catch (Exception error)
            {
                warn($"Some places are missing on the map in this raid: {error}");
            }
        }
        else if (_drawing is { IsCompleted: true })
        {
            if (_drawing.IsCompletedSuccessfully)
            {
                Ready = _drawing.Result;
                foreach (DangerSign sign in Ready.Signs)
                {
                    (float x, float z) = sheets.InWorld(sign.X, sign.Z);
                    _fixed.Add(sign.Kind == DangerKind.Mines
                        ? new Place(IconKind.Mines, Words.Get("Minefield"), Words.Get("keep out"), new Vector3(x, 0, z))
                        : new Place(IconKind.Sniper, Words.Get("Snipers"), Words.Get("they shoot at everybody who comes here"), new Vector3(x, 0, z)));
                }
            }
            else
            {
                warn($"Dangerous ground cannot be drawn: {_drawing.Exception?.InnerException}");
            }

            _drawing = null;
        }
    }

    /// <summary>The picture is large; the game has its own copy now.</summary>
    public void Taken() => Ready = null;

    public void AddTo(List<Place> found, Player you, float now)
    {
        found.AddRange(_fixed);
        if (_doors.Count == 0)
        {
            return;
        }

        if (now >= _nextKeys)
        {
            _nextKeys = now + ReadKeysEvery;
            ReadKeys(you);
        }

        foreach ((WorldInteractiveObject door, string key, Vector3 at) in _doors)
        {
            if (_keys.Contains(key) && door != null && door.DoorState == EDoorState.Locked)
            {
                found.Add(new Place(IconKind.Key, Words.Get("Locked"), Words.With("you carry {0}", Places.Text(key + " Name")), at) { Small = true });
            }
        }
    }

    private void Read(int step)
    {
        switch (step)
        {
            case 0 when settings.Dangers.Value:
                foreach (BorderZone zone in All<BorderZone>())
                {
                    AddArea(zone);
                }

                break;
            case 1 when settings.Passages.Value:
                foreach (TransitPoint passage in All<TransitPoint>())
                {
                    if (passage.parameters is { active: true } about)
                    {
                        string map = Places.Text(about.target + " Name"), text = Places.Text(about.description ?? "");
                        _fixed.Add(new Place(IconKind.Passage, map.EndsWith(" Name", StringComparison.Ordinal) ? text : map, Words.Get("Way to another map"), passage.transform.position));
                    }
                }

                break;
            case 2 when settings.Doors.Value:
                foreach (WorldInteractiveObject door in All<WorldInteractiveObject>())
                {
                    if (door.KeyId is { Length: > 0 } key && door.DoorState == EDoorState.Locked && door.Operatable)
                    {
                        _doors.Add((door, key, door.transform.position));
                    }
                }

                break;
            case 3 when settings.Details.Value:
                foreach (Switch lever in All<Switch>())
                {
                    if (lever.ExfiltrationPoint is { } exit && exit != null && exit.Settings?.Name is { Length: > 0 } name)
                    {
                        _fixed.Add(new Place(IconKind.Switch, Words.Get("Switch"), Words.With("for the exit {0}", Places.Text(name)), lever.transform.position) { Small = true });
                    }
                }

                break;
            case 4 when settings.Details.Value:
                foreach (StationaryWeapon gun in All<StationaryWeapon>())
                {
                    _fixed.Add(new Place(IconKind.Gun, Words.Get("Mounted gun"), gun.Template is { Length: > 0 } kind && Places.Text(kind + " Name") is var called && !called.EndsWith(" Name", StringComparison.Ordinal) ? called : "", gun.transform.position) { Small = true });
                }

                break;
            case 5:
                if (settings.Details.Value)
                {
                    foreach ((float x, float z, int count) in DangerSheet.Groups([.. All<MineDirectional>().Select(mine => mine.transform.position).Select(at => (at.x, at.z))], MinesTogether))
                    {
                        _fixed.Add(new Place(IconKind.Mines, count == 1 ? Words.Get("A mine") : Words.With("{0} mines", count.ToString()), Words.Get("watch your step"), new Vector3(x, 0, z)) { Small = true });
                    }
                }

                if (_areas.Count > 0)
                {
                    DangerArea[] areas = [.. _areas.Select(OnSheet)];
                    _drawing = Task.Run(() => DangerSheet.Draw(areas, sheets.MinX, sheets.MinZ, sheets.Width, sheets.Height));
                }

                break;
        }
    }

    private DangerArea OnSheet(DangerArea area)
    {
        var outline = new float[area.Outline.Length];
        for (int i = 0; i + 1 < outline.Length; i += 2)
        {
            (outline[i], outline[i + 1]) = sheets.OnSheet(area.Outline[i], area.Outline[i + 1]);
        }

        return area with { Outline = outline };
    }

    private void AddArea(BorderZone zone)
    {
        DangerKind? kind = zone.TryCast<Minefield>() is not null ? DangerKind.Mines : zone.TryCast<SniperFiringZone>() is not null ? DangerKind.Snipers : null;
        BoxCollider? box = zone.Collider != null ? zone.Collider : zone.GetComponent<BoxCollider>();
        if (kind is null || box == null)
        {
            return;
        }

        Vector3 middle = box.center, half = box.size / 2;
        var corners = new List<(float X, float Z)>();
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = box.transform.TransformPoint(middle + new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z));
            corners.Add((corner.x, corner.z));
        }

        _areas.Add(new DangerArea(kind.Value, DangerArea.Around(corners)));
    }

    private void ReadKeys(Player you)
    {
        _keys.Clear();
        _items.Clear();
        you.Profile?.Inventory?.GetPlayerItemsNonAlloc(_items, EPlayerItems.Equipment);
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i]?.StringTemplateId is { } kind)
            {
                _keys.Add(kind);
            }
        }
    }

    private static List<T> All<T>() where T : Component
    {
        var all = new List<T>();
        foreach (UnityEngine.Object thing in UnityEngine.Object.FindObjectsByType(Il2CppType.Of<T>(), FindObjectsSortMode.None))
        {
            if (thing != null && thing.TryCast<T>() is { } found)
            {
                all.Add(found);
            }
        }

        return all;
    }
}
