namespace BodyStack.Server.Domain.Watch;

/// <summary>
/// What the watch measured in one ten-minute interval. <see cref="Kilocalories"/> holds only energy above rest.
/// </summary>
public readonly record struct ActivitySample(
    DateTimeOffset Start,
    double Kilocalories,
    int Steps)
{
    public static readonly TimeSpan Length = TimeSpan.FromMinutes(10);

    public TimeRange Time => new(Start, Start + Length);
}

/// <param name="Type">Stable lowercase key such as "running".</param>
/// <param name="Kilocalories">
/// Energy as shown on the watch, which includes resting energy. Null when the watch recorded none.
/// </param>
public sealed record Workout(
    string Id,
    string Type,
    DateTimeOffset Start,
    TimeSpan Duration,
    double? Kilocalories,
    double? DistanceMeters,
    double? AscentMeters,
    double? DescentMeters,
    double? AverageHeartRate,
    double? MaxHeartRate,
    IReadOnlyList<HeartRateZone> HeartRateZones)
{
    public TimeRange Time => new(Start, Start + Duration);

    /// <summary>The offset from UTC where the workout took place. Null when Suunto did not say.</summary>
    public TimeSpan? UtcOffset { get; init; }

    public double? TrainingStressScore { get; init; }

    /// <summary>In degrees Celsius, as felt by the watch.</summary>
    public double? AverageTemperature { get; init; }
}

public sealed record HeartRateZone(int Zone, double LowerLimit, double Seconds);

/// <remarks>Whatever the watch did not measure is null, never zero.</remarks>
public sealed record SleepSession(DateTimeOffset Start, TimeSpan Duration, bool IsNap)
{
    public DateTimeOffset End => Start + Duration;

    /// <summary>Average heart rate variability in milliseconds.</summary>
    public double? AverageHrv { get; init; }

    /// <summary>In beats per minute.</summary>
    public double? LowestHeartRate { get; init; }

    /// <summary>In beats per minute.</summary>
    public double? AverageHeartRate { get; init; }

    public TimeSpan? Deep { get; init; }
    public TimeSpan? Light { get; init; }
    public TimeSpan? Rem { get; init; }

    /// <summary>Time awake after falling asleep.</summary>
    public TimeSpan? Awake { get; init; }

    public TimeSpan? FallingAsleep { get; init; }
}

public sealed record BodyProfile(double WeightKg, double HeightCm, DateOnly BirthDate, string Gender)
{
    public int GetAge(DateOnly on)
    {
        var age = on.Year - BirthDate.Year;
        return BirthDate > on.AddYears(-age) ? age - 1 : age;
    }
}

/// <summary>Everything drawn from an account's Suunto connection.</summary>
/// <param name="Activity">In order of time.</param>
public sealed record WatchData(
    IReadOnlyList<ActivitySample> Activity,
    IReadOnlyList<Workout> Workouts,
    IReadOnlyList<SleepSession> Sleep,
    BodyProfile Profile)
{
    /// <summary>What happened later is not known yet. Null when the data is up to date.</summary>
    public DateTimeOffset? KnownUntil { get; init; }

    /// <summary>Nothing newer comes until the person connects the watch again.</summary>
    public bool IsLast { get; init; }

    /// <summary>The samples that overlap a period. Years of samples are searched once for every day, so not one by one.</summary>
    public IReadOnlyList<ActivitySample> ActivityDuring(TimeRange period)
    {
        var from = FirstStartingAfter(period.Start - ActivitySample.Length);
        var to = FirstStartingAfter(period.End - TimeSpan.FromTicks(1));
        return Activity.Skip(from).Take(to - from).ToList();
    }

    /// <summary>The first moment the watch recorded anything. Null when it never did.</summary>
    public DateTimeOffset? FirstMoment => Activity.Select(sample => sample.Start).Take(1)
        .Concat(Workouts.Select(workout => workout.Start))
        .Concat(Sleep.Select(sleep => sleep.End))
        .Select(moment => (DateTimeOffset?)moment)
        .Min();

    private int FirstStartingAfter(DateTimeOffset moment)
    {
        var (low, high) = (0, Activity.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            (low, high) = Activity[middle].Start > moment ? (low, middle) : (middle + 1, high);
        }

        return low;
    }
}
