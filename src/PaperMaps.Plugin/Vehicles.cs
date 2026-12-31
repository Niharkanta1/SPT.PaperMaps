using EFT;
using EFT.MovingPlatforms;
using EFT.Vehicle;
using UnityEngine;

namespace PaperMaps;

/// <summary>
/// Knows where the BTR drives and when the armored train comes and goes. It only reads, and asks the game anew each time,
/// because the BTR appears some time after the raid has begun.
/// </summary>
internal sealed class Vehicles(Settings settings, Action<string> tell)
{
    /// <summary>Dark steel, unlike everybody and everything else on the map.</summary>
    private const int Steel = 0x34424f;
    private const float LookEvery = 5;

    /// <summary>Steps along the rails when the stop is looked for.</summary>
    private const int Steps = 2000;
    private readonly List<Locomotive> _trains = [];
    private readonly Dictionary<int, Vector3?> _stops = [];
    private readonly HashSet<int> _told = [];
    private float _nextLook;

    public void AddTo(List<Person> found, GameWorld world, float now)
    {
        if (!settings.Vehicles.Value)
        {
            return;
        }

        if (world.BtrController?.BtrView is { } car && car != null)
        {
            AddCar(found, car);
        }

        if (now >= _nextLook)
        {
            _nextLook = now + LookEvery;
            FindTrains(world);
        }

        for (int i = 0; i < _trains.Count; i++)
        {
            if (_trains[i] != null)
            {
                AddTrain(found, _trains[i], i);
            }
        }
    }

    /// <summary>The places where the BTR stops, on maps where it drives.</summary>
    public void AddTo(List<Place> found, GameWorld world)
    {
        if (!settings.Vehicles.Value || world.BtrController is not { BtrView: { } car, MapPathsConfiguration.PathDestinations: { } stops } || car == null)
        {
            return;
        }

        for (int i = 0; i < stops.Count; i++)
        {
            if (stops[i] != null)
            {
                found.Add(new Place(IconKind.CarStop, Words.Get("BTR stop"), "", stops[i].transform.position) { Small = true });
            }
        }
    }

    private static void AddCar(List<Person> found, BTRView car)
    {
        Vector3 at = car.transform.position;

        // It waits below the map or at its middle until it comes, and goes back to its depot in the end.
        if (car.RouteState != EVehicleRouteState.OnRoute || !car.gameObject.activeInHierarchy || at.sqrMagnitude < 1)
        {
            return;
        }

        int rest = car.TimeToEndPause;
        string detail = car.BtrState == EBtrState.Running ? Words.Get("driving")
            : rest > 0 ? Words.With("standing, leaves in {0}", TrainTimes.Clock(rest))
            : Words.Get("standing");
        found.Add(new Person(-1, PersonKind.Enemy, Steel, Words.Get("BTR"), at, car.transform.eulerAngles.y) { Sign = IconKind.Car, Label = Words.Get("BTR"), Detail = detail });
    }

    private void FindTrains(GameWorld world)
    {
        _trains.Clear();
        for (int i = 0; i < (world.Platforms?.Length ?? 0); i++)
        {
            if (world.Platforms![i] is { } platform && platform != null && platform.TryCast<Locomotive>() is { Initialized: true } train)
            {
                _trains.Add(train);
            }
        }
    }

    private void AddTrain(List<Person> found, Locomotive train, int number)
    {
        if (train._travelStateTiming is not { } timing)
        {
            return;
        }

        var starts = new float[timing.Length];
        for (int i = 0; i < starts.Length; i++)
        {
            starts[i] = timing[i];
        }

        TrainTimes times = TrainTimes.Of((DateTimeExtensions.UtcNow.Ticks - train._depart.Ticks) / (double)TimeSpan.TicksPerSecond, starts);
        if (_told.Add(number * 10 + (int)times.Step))
        {
            tell(FormattableString.Invariant($"Armored train {number}: {times.Step}, {times.Seconds} s, at {train.transform.position}, stop {StopOf(train, starts, number)}, timetable {string.Join(' ', starts)}"));
        }

        if (times.Step == TrainStep.Away)
        {
            return;
        }

        // While it is awaited, its sign stands where it will stop.
        Vector3? at = times.Step == TrainStep.Awaited ? StopOf(train, starts, number) : train.transform.position;
        if (at is not { } place)
        {
            return;
        }

        string name = Words.Get("Armored train");
        string detail = times.Step switch
        {
            TrainStep.Awaited or TrainStep.Arriving => Words.With("arrives in {0}", TrainTimes.Clock(times.Seconds)),
            TrainStep.Standing => Words.With("standing, leaves in {0}", TrainTimes.Clock(times.Seconds)),
            _ => Words.Get("leaving"),
        };
        string label = times.Seconds > 0 ? $"{name} {TrainTimes.Rough(times.Seconds)}" : name;
        found.Add(new Person(-2 - number, PersonKind.Enemy, Steel, name, place, 0) { Sign = IconKind.Train, Label = label, Detail = detail, Faint = times.Step == TrainStep.Awaited });
    }

    /// <summary>Follows the rails as far as the train has come when it arrives.</summary>
    private Vector3? StopOf(Locomotive train, float[] starts, int number)
    {
        if (_stops.TryGetValue(number, out Vector3? known))
        {
            return known;
        }

        Vector3? stop = null;
        if (starts.Length > 2 && train.Spline is { } rails && rails != null && train.MovementCurve is { } curve)
        {
            float left = curve.Evaluate(starts[2]);
            Vector3 last = rails.GetPoint(0);
            for (int i = 1; i <= Steps && left > 0; i++)
            {
                Vector3 next = rails.GetPoint((float)i / Steps);
                left -= Vector3.Distance(last, next);
                last = next;
            }

            stop = last;
        }

        _stops.Add(number, stop);
        return stop;
    }
}
