namespace BodyStack.Server.Domain.Statistics;

/// <summary>The difference between the averages of two groups of days.</summary>
/// <param name="Difference">The first group's average minus the second's.</param>
/// <param name="Margin">How far the real difference can be from the measured one, at the asked confidence.</param>
/// <remarks>
/// Welch's comparison (1947), which allows groups of unequal size and spread, made wider when neighbouring days are
/// alike (<see cref="DailySeries"/>).
/// </remarks>
public sealed record GroupComparison(double Difference, double Margin)
{
    public double Low => Difference - Margin;

    public double High => Difference + Margin;

    /// <summary>Whether chance alone is an unlikely explanation.</summary>
    public bool IsVisible => Math.Abs(Difference) > Margin;

    /// <param name="group">At least two values.</param>
    /// <param name="others">At least two values, on other days than <paramref name="group"/>.</param>
    public static GroupComparison Of(
        IReadOnlyList<(DateOnly Date, double Value)> group, IReadOnlyList<(DateOnly Date, double Value)> others, double confidence)
    {
        var (first, second) = (group.Average(v => v.Value), others.Average(v => v.Value));
        var firstPulls = DailySeries.PullsOnAverage(group, first);
        var secondPulls = DailySeries.PullsOnAverage(others, second, sign: -1);

        var variance = DailySeries.Variance([.. firstPulls, .. secondPulls]);
        return new GroupComparison(
            first - second,
            variance == 0 ? 0 : StudentT.TwoSided(confidence, Freedom(Spread(firstPulls), group.Count, Spread(secondPulls), others.Count)) * Math.Sqrt(variance));

        static double Spread(List<(DateOnly Date, double Pull)> pulls) => pulls.Sum(p => p.Pull * p.Pull);
    }

    /// <summary>The Welch-Satterthwaite equation.</summary>
    private static double Freedom(double first, int firstCount, double second, int secondCount)
        => (first + second) * (first + second)
            / ((first * first / (firstCount - 1)) + (second * second / (secondCount - 1)));
}
