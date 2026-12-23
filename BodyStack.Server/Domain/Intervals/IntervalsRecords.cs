using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Intervals;

/// <summary>What is drawn from intervals.icu. Each kind is asked for, and can fail, on its own.</summary>
public enum IntervalsKind
{
    /// <summary>Weight, eaten energy, sleep and heart rate, a record for each day.</summary>
    Days,
    Workouts,
    Races,
}

/// <summary>When one kind was last stored. Without it, the whole history is still to be fetched.</summary>
public sealed class IntervalsFetch
{
    public Guid AccountId { get; init; }
    public IntervalsKind Kind { get; init; }
    public DateTimeOffset FetchedAt { get; set; }
}

/// <summary>
/// What intervals.icu says about a day besides the weight. Used only where Fitatu or Suunto has nothing (ADR 0008).
/// Whatever is not known is null, never zero.
/// </summary>
public sealed record IntervalsDay
{
    public Guid AccountId { get; init; }
    public DateOnly Date { get; init; }

    /// <summary>Eaten during the whole day.</summary>
    public int? Kilocalories { get; init; }

    /// <summary>In grams.</summary>
    public decimal? Protein { get; init; }

    /// <summary>In grams.</summary>
    public decimal? Fat { get; init; }

    /// <summary>In grams.</summary>
    public decimal? Carbohydrate { get; init; }

    /// <summary>The night that ended on this day. intervals.icu does not say when it began or ended.</summary>
    public int? SleepSeconds { get; init; }

    /// <summary>In milliseconds.</summary>
    public double? Hrv { get; init; }

    /// <summary>In beats per minute.</summary>
    public int? RestingHeartRate { get; init; }

    public bool IsEmpty => this with { AccountId = default, Date = default } == new IntervalsDay();
}

/// <summary>A workout from intervals.icu. Its positions are never asked for.</summary>
public sealed record IntervalsWorkout
{
    public const int MaxIdLength = 64;

    public Guid AccountId { get; init; }
    public required string Id { get; init; }

    /// <summary>The same keys as for the workouts from Suunto, such as "running".</summary>
    public required string Type { get; init; }

    /// <summary>The day on which it started, in the account's time zone.</summary>
    public DateOnly Date { get; init; }

    public DateTimeOffset StartedAt { get; init; }
    public int DurationSeconds { get; init; }

    /// <summary>Nobody says whether resting energy is in it, so it is only shown and never added to anything.</summary>
    public int? Kilocalories { get; init; }

    public double? DistanceMeters { get; init; }
    public double? AscentMeters { get; init; }
    public double? AverageHeartRate { get; init; }

    public TimeRange Time => new(StartedAt, StartedAt.AddSeconds(DurationSeconds));

    /// <summary>
    /// The workouts that are not known yet. The same one can come from two services, or twice into intervals.icu, and
    /// nobody does two workouts at once.
    /// </summary>
    public static IReadOnlyList<IntervalsWorkout> WithoutThoseAt(
        IEnumerable<TimeRange> known, IEnumerable<IntervalsWorkout> workouts)
    {
        var taken = known.ToList();
        var others = new List<IntervalsWorkout>();
        foreach (var workout in workouts.OrderByDescending(workout => workout.DurationSeconds).ThenBy(workout => workout.Id, StringComparer.Ordinal))
        {
            if (!taken.Exists(workout.Time.Overlaps))
            {
                taken.Add(workout.Time);
                others.Add(workout);
            }
        }

        return others.OrderBy(workout => workout.StartedAt).ToList();
    }
}

/// <summary>
/// A race in the calendar of intervals.icu. It follows that calendar. The person's own <see cref="Races.Race"/> never
/// does, and only the two marks here say what the person decided about the pair.
/// </summary>
public sealed record PlannedRace
{
    public Guid AccountId { get; init; }
    public required string Id { get; init; }

    /// <summary>Empty when it has none there.</summary>
    public required string Name { get; init; }

    public DateOnly Date { get; init; }

    /// <summary>Null when it is missing there, or not a distance the app can plan.</summary>
    public double? DistanceMeters { get; init; }

    /// <summary>The time to finish in, if it says one.</summary>
    public int? TargetSeconds { get; init; }

    /// <summary>The person's race that the person said is this one. It may have been deleted since.</summary>
    public Guid? RaceId { get; init; }

    /// <summary>The person said that it is none of their races.</summary>
    public bool IsSeparate { get; init; }
}
