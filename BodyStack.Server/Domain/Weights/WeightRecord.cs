namespace BodyStack.Server.Domain.Weights;

public enum WeightSource
{
    /// <summary>Entered by hand.</summary>
    Manual,

    /// <summary>Read from a CSV file.</summary>
    File,

    /// <summary>Drawn from intervals.icu. Goes away with the connection.</summary>
    Intervals,
}

/// <summary>What the person weighed on one day.</summary>
/// <remarks>
/// A day can have one weight of the person's own, by hand or from a file, and one from intervals.icu. Their own wins,
/// and the other one is there again when they delete it.
/// </remarks>
public sealed class WeightRecord
{
    public const decimal MinKilograms = 20;
    public const decimal MaxKilograms = 400;

    public Guid AccountId { get; init; }
    public DateOnly Date { get; init; }
    public WeightSource Source { get; init; }

    /// <summary>With at most two decimals.</summary>
    public decimal Kilograms { get; set; }

    public static decimal Round(decimal kilograms) => Math.Round(kilograms, 2, MidpointRounding.AwayFromZero);

    public static bool IsSensible(decimal kilograms) => kilograms is >= MinKilograms and <= MaxKilograms;
}
