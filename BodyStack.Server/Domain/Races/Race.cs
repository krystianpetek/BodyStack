using System.Text.Json.Serialization;

namespace BodyStack.Server.Domain.Races;

/// <summary>A race somebody plans to run. Its route is kept only as length and heights, never as positions.</summary>
public sealed class Race
{
    public const int MaxNameLength = 80;

    public Guid AccountId { get; init; }
    public Guid Id { get; init; }
    public required string Name { get; set; }
    public DateOnly Date { get; set; }

    public double DistanceMeters { get; set; }
    public double AscentMeters { get; set; }

    /// <summary>See <see cref="RaceRoute.Heights"/>.</summary>
    public double[]? Heights { get; set; }

    /// <summary>Null until the person saves one.</summary>
    public RacePlan? Plan { get; set; }

    public RaceRoute GetRoute()
        => (Heights is null ? RaceRoute.FromTotals(DistanceMeters, AscentMeters) : RaceRoute.FromHeights(DistanceMeters, Heights))
            ?? throw new InvalidOperationException("The stored route is not sensible.");
}

/// <summary>What the person means to do about fuel.</summary>
/// <param name="Seconds">Time at the finish.</param>
/// <param name="CarbohydrateDayBefore">In grams.</param>
/// <param name="GelGrams">Carbohydrate in one gel.</param>
public sealed record RacePlan(int Seconds, int CarbohydrateDayBefore, int Gels, int GelGrams)
{
    public const int DefaultGelGrams = 25;
    public const int MaxGels = 60;
    public const int MaxSeconds = 48 * 3600;

    [JsonIgnore]
    public bool IsSensible
        => Seconds is >= 60 and <= MaxSeconds
            && CarbohydrateDayBefore is >= 0 and <= 2000
            && Gels is >= 0 and <= MaxGels
            && GelGrams is >= 5 and <= 100;
}
