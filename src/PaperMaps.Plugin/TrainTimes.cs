namespace PaperMaps;

public enum TrainStep
{
    /// <summary>Not here yet, or gone for good.</summary>
    Away,
    Awaited,
    Arriving,
    Standing,
    Leaving,
}

/// <summary>What the timetable of the armored train says. Free of game code.</summary>
/// <param name="Seconds">Until it stands at its stop, or until it leaves. 0 for the other steps.</param>
public readonly record struct TrainTimes(TrainStep Step, int Seconds)
{
    /// <param name="since">Seconds since the train set out, below 0 before that.</param>
    /// <param name="starts">When each step of the game begins: not started, on its way, arrived, departing, on its way back, finished.</param>
    public static TrainTimes Of(double since, IReadOnlyList<float> starts)
    {
        if (starts.Count < 5 || (starts.Count > 5 && starts[5] > 0 && since >= starts[5]))
        {
            return default;
        }

        return since < 0 ? new(TrainStep.Awaited, Until(starts[2]))
            : since < starts[2] ? new(TrainStep.Arriving, Until(starts[2]))
            : since < starts[3] ? new(TrainStep.Standing, Until(starts[3]))
            : new(TrainStep.Leaving, 0);

        int Until(float then) => (int)Math.Ceiling(then - since);
    }

    /// <summary>Minutes and seconds, such as 4:05.</summary>
    public static string Clock(int seconds) => FormattableString.Invariant($"{seconds / 60}:{seconds % 60:00}");

    /// <summary>For the sign on the map: whole minutes, so that it changes rarely, and the last minute in steps of ten seconds.</summary>
    public static string Rough(int seconds) => Clock(seconds > 60 ? (seconds + 59) / 60 * 60 : (seconds + 9) / 10 * 10);
}
