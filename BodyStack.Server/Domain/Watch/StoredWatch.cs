namespace BodyStack.Server.Domain.Watch;

/// <summary>What is known about the last export from Suunto besides the samples, nights and workouts.</summary>
public sealed class WatchExport
{
    public Guid AccountId { get; init; }

    /// <summary>The connection it came through. It must not be shown after connecting again.</summary>
    public DateTimeOffset ConnectedAt { get; set; }

    /// <summary>What the watch sent later is not in it.</summary>
    public DateTimeOffset FetchedAt { get; set; }

    public double WeightKg { get; set; }
    public double HeightCm { get; set; }
    public DateOnly BirthDate { get; set; }
    public required string Gender { get; set; }
}

/// <summary>The activity samples of one calendar month in UTC, packed together (ADR 0009).</summary>
public sealed class WatchMonth
{
    public Guid AccountId { get; init; }

    /// <summary>The first day of the month.</summary>
    public DateOnly Month { get; init; }

    /// <summary>See <see cref="PackedSamples"/>.</summary>
    public required byte[] Samples { get; set; }
}
