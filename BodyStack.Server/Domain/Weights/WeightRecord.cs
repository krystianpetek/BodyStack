namespace BodyStack.Server.Domain.Weights;

/// <summary>What the person weighed on one day. A day has at most one weight.</summary>
public sealed class WeightRecord
{
    public const decimal MinKilograms = 20;
    public const decimal MaxKilograms = 400;

    public Guid AccountId { get; init; }
    public DateOnly Date { get; init; }

    /// <summary>With at most two decimals.</summary>
    public decimal Kilograms { get; set; }

    public static decimal Round(decimal kilograms) => Math.Round(kilograms, 2, MidpointRounding.AwayFromZero);

    public static bool IsSensible(decimal kilograms) => kilograms is >= MinKilograms and <= MaxKilograms;
}
