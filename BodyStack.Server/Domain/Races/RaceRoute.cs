namespace BodyStack.Server.Domain.Races;

/// <summary>A short piece of a route.</summary>
/// <param name="CostPerMeter">Energy in J per kilogram and metre, from <see cref="RunningCost"/>.</param>
/// <param name="AscentMeters">What the runner climbs on it.</param>
public readonly record struct RoutePiece(double Meters, double CostPerMeter, double AscentMeters);

/// <summary>What the calculation knows about a route: how long it is and how it goes up and down, but never where it is.</summary>
public sealed class RaceRoute
{
    public const double MinMeters = 1_000;
    public const double MaxMeters = 200_000;
    public const double MaxAscentMeters = 20_000;
    public const double MinHeight = -500;
    public const double MaxHeight = 9_000;
    public const int MaxHeights = 401;

    /// <summary>Smaller ups and downs than this are noise of the measurement.</summary>
    private const double NoiseMeters = 2;

    private const int PiecesWithoutHeights = 200;

    private RaceRoute(double distanceMeters, double ascentMeters, double descentMeters, IReadOnlyList<double>? heights)
    {
        DistanceMeters = distanceMeters;
        AscentMeters = ascentMeters;
        DescentMeters = descentMeters;
        Heights = heights;
    }

    public double DistanceMeters { get; }
    public double AscentMeters { get; }
    public double DescentMeters { get; }

    /// <summary>Metres above the sea at even distances from the start to the finish. Null when only the total is known.</summary>
    public IReadOnlyList<double>? Heights { get; }

    /// <returns>Null when the numbers cannot describe a race.</returns>
    public static RaceRoute? FromHeights(double distanceMeters, IReadOnlyList<double> heights)
    {
        if (!IsSensibleDistance(distanceMeters)
            || heights.Count is < 2 or > MaxHeights
            || heights.Any(height => height is not (>= MinHeight and <= MaxHeight)))
        {
            return null;
        }

        var (ascent, descent) = AddUp(heights);
        return new RaceRoute(distanceMeters, ascent, descent, heights);
    }

    /// <summary>A route of which only the length and the ascent are known. It is taken to end as high as it starts.</summary>
    /// <returns>Null when the numbers cannot describe a race.</returns>
    public static RaceRoute? FromTotals(double distanceMeters, double ascentMeters)
        => IsSensibleDistance(distanceMeters)
            && ascentMeters is >= 0 and <= MaxAscentMeters
            && 2 * ascentMeters / distanceMeters <= RunningCost.MaxSlope
                ? new RaceRoute(distanceMeters, ascentMeters, ascentMeters, heights: null)
                : null;

    public IReadOnlyList<RoutePiece> GetPieces()
    {
        if (Heights is null)
        {
            // Half of the way up and half of it down, all equally steep, and mixed evenly over the whole route.
            var slope = 2 * AscentMeters / DistanceMeters;
            var cost = (RunningCost.PerMeter(slope) + RunningCost.PerMeter(-slope)) / 2;
            return Enumerable
                .Repeat(new RoutePiece(DistanceMeters / PiecesWithoutHeights, cost, AscentMeters / PiecesWithoutHeights), PiecesWithoutHeights)
                .ToList();
        }

        var length = DistanceMeters / (Heights.Count - 1);
        return Heights.Zip(Heights.Skip(1), (from, to) =>
            new RoutePiece(length, RunningCost.PerMeter((to - from) / length), Math.Max(0, to - from))).ToList();
    }

    private static bool IsSensibleDistance(double meters) => meters is >= MinMeters and <= MaxMeters;

    /// <summary>Adds up the climbs and descents between turning points, leaving out the ones that are only noise.</summary>
    private static (double Ascent, double Descent) AddUp(IReadOnlyList<double> heights)
    {
        var (ascent, descent) = (0.0, 0.0);
        var (counted, lowest, highest) = (heights[0], heights[0], heights[0]);
        var direction = 0;

        foreach (var height in heights)
        {
            lowest = Math.Min(lowest, height);
            highest = Math.Max(highest, height);
            if (direction >= 0 && highest - height >= NoiseMeters)
            {
                ascent += direction > 0 ? highest - counted : 0;
                (counted, lowest, direction) = (highest, height, -1);
            }
            else if (direction <= 0 && height - lowest >= NoiseMeters)
            {
                descent += direction < 0 ? counted - lowest : 0;
                (counted, highest, direction) = (lowest, height, 1);
            }
        }

        return direction switch
        {
            > 0 => (ascent + highest - counted, descent),
            < 0 => (ascent, descent + counted - lowest),
            _ => (0, 0),
        };
    }
}
