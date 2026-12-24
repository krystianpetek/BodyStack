namespace BodyStack.Server.Domain.Watch;

/// <summary>A night or a nap as stored. Whatever the watch did not measure is null, never zero.</summary>
/// <remarks>A date can have more than one night, when somebody got up and went back to sleep.</remarks>
public sealed class SleepRecord
{
    public Guid AccountId { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public bool IsNap { get; init; }

    /// <summary>The day the sleep belongs to, which is the day of waking up.</summary>
    public DateOnly Date { get; init; }

    public int DurationSeconds { get; init; }

    /// <summary>In milliseconds.</summary>
    public double? AverageHrv { get; init; }

    /// <summary>In beats per minute.</summary>
    public double? LowestHeartRate { get; init; }

    /// <summary>In beats per minute.</summary>
    public double? AverageHeartRate { get; init; }

    public int? DeepSeconds { get; init; }
    public int? LightSeconds { get; init; }
    public int? RemSeconds { get; init; }

    /// <summary>Time awake after falling asleep.</summary>
    public int? AwakeSeconds { get; init; }

    public int? FallingAsleepSeconds { get; init; }

    public static SleepRecord From(Guid accountId, DateOnly date, SleepSession sleep) => new()
    {
        AccountId = accountId,
        StartedAt = sleep.Start.ToUniversalTime(),
        IsNap = sleep.IsNap,
        Date = date,
        DurationSeconds = ToSeconds(sleep.Duration)!.Value,
        AverageHrv = sleep.AverageHrv,
        LowestHeartRate = sleep.LowestHeartRate,
        AverageHeartRate = sleep.AverageHeartRate,
        DeepSeconds = ToSeconds(sleep.Deep),
        LightSeconds = ToSeconds(sleep.Light),
        RemSeconds = ToSeconds(sleep.Rem),
        AwakeSeconds = ToSeconds(sleep.Awake),
        FallingAsleepSeconds = ToSeconds(sleep.FallingAsleep),
    };

    public SleepSession ToSession() => new(StartedAt, TimeSpan.FromSeconds(DurationSeconds), IsNap)
    {
        AverageHrv = AverageHrv,
        LowestHeartRate = LowestHeartRate,
        AverageHeartRate = AverageHeartRate,
        Deep = ToTime(DeepSeconds),
        Light = ToTime(LightSeconds),
        Rem = ToTime(RemSeconds),
        Awake = ToTime(AwakeSeconds),
        FallingAsleep = ToTime(FallingAsleepSeconds),
    };

    private static int? ToSeconds(TimeSpan? time) => time is { } value ? (int)Math.Round(value.TotalSeconds) : null;

    private static TimeSpan? ToTime(int? seconds) => seconds is { } value ? TimeSpan.FromSeconds(value) : null;
}

/// <summary>A workout as stored. Whatever the watch did not measure is null, never zero. Positions are never stored.</summary>
public sealed class WorkoutRecord
{
    public Guid AccountId { get; init; }

    /// <summary>Suunto's own id.</summary>
    public required string Id { get; init; }

    /// <summary>Stable lowercase key such as "running".</summary>
    public required string Type { get; init; }

    /// <summary>The day on which the workout started, in the account's time zone.</summary>
    public DateOnly Date { get; init; }

    public DateTimeOffset StartedAt { get; init; }

    /// <summary>What the clock showed where the workout took place.</summary>
    public DateTime LocalStart { get; init; }

    /// <summary>What the same clock showed at the end.</summary>
    public DateTime LocalEnd { get; init; }

    public int DurationSeconds { get; init; }

    /// <summary>As shown on the watch, which includes resting energy.</summary>
    public double? Kilocalories { get; init; }

    public double? DistanceMeters { get; init; }
    public double? AscentMeters { get; init; }
    public double? DescentMeters { get; init; }
    public double? TrainingStressScore { get; init; }
    public double? AverageHeartRate { get; init; }
    public double? MaxHeartRate { get; init; }

    /// <summary>In degrees Celsius.</summary>
    public double? AverageTemperature { get; init; }

    public Workout ToWorkout() => new(
        Id, Type, StartedAt, TimeSpan.FromSeconds(DurationSeconds), Kilocalories, DistanceMeters, AscentMeters, DescentMeters,
        AverageHeartRate, MaxHeartRate, HeartRateZones: []) // zones are not stored, and nothing shows them
    {
        UtcOffset = LocalStart - StartedAt.UtcDateTime,
        TrainingStressScore = TrainingStressScore,
        AverageTemperature = AverageTemperature,
    };

    /// <param name="timeZone">The account's own, used for the clock when Suunto did not say where the workout took place.</param>
    public static WorkoutRecord From(Guid accountId, DateOnly date, TimeZoneInfo timeZone, Workout workout)
    {
        var localStart = workout.Start.ToOffset(workout.UtcOffset ?? timeZone.GetUtcOffset(workout.Start)).DateTime;
        return new()
        {
            AccountId = accountId,
            Id = workout.Id,
            Type = workout.Type,
            Date = date,
            StartedAt = workout.Start.ToUniversalTime(),
            LocalStart = localStart,
            LocalEnd = localStart + workout.Duration,
            DurationSeconds = (int)Math.Round(workout.Duration.TotalSeconds),
            Kilocalories = workout.Kilocalories,
            DistanceMeters = workout.DistanceMeters,
            AscentMeters = workout.AscentMeters,
            DescentMeters = workout.DescentMeters,
            TrainingStressScore = workout.TrainingStressScore,
            AverageHeartRate = workout.AverageHeartRate,
            MaxHeartRate = workout.MaxHeartRate,
            AverageTemperature = workout.AverageTemperature,
        };
    }
}
