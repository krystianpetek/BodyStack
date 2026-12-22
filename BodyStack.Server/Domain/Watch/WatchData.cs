namespace BodyStack.Server.Domain.Watch;

/// <summary>
/// What the watch measured in one ten-minute interval. <see cref="Kilocalories"/> holds only energy above rest.
/// </summary>
public readonly record struct ActivitySample(
    DateTimeOffset Start,
    double Kilocalories,
    int Steps,
    double? HeartRate,
    double? HeartRateVariability)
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
}

public sealed record HeartRateZone(int Zone, double LowerLimit, double Seconds);

public sealed record SleepSession(DateTimeOffset Start, TimeSpan Duration, bool IsNap)
{
    public DateTimeOffset End => Start + Duration;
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
public sealed record WatchData(
    IReadOnlyList<ActivitySample> Activity,
    IReadOnlyList<Workout> Workouts,
    IReadOnlyList<SleepSession> Sleep,
    BodyProfile Profile);
