namespace BodyStack.Server.Domain.Races;

/// <summary>Least squares for y = perKilometer * kilometres + perMeter * metres of ascent, with nothing left over at zero.</summary>
internal sealed record Regression(double PerKilometer, double PerMeter, double PerMeterError, double RelativeDeviation)
{
    /// <summary>BodyStack's own choice: the ascent has to differ by more than the error of measuring it.</summary>
    private const double SmallestSpread = 0.25;

    /// <summary>Whether the cost of a metre of ascent is known well enough. It can still be impossible, see <see cref="RunningLimits"/>.</summary>
    public bool KnowsAscent => PerMeterError <= 0.3 * PerMeter;

    /// <summary>
    /// Whether the runs differ enough in ascent to tell what it costs. When all have about the same, its cost cannot be
    /// told from anything else that is the same in every run. When it grows with the distance, it cannot be told from that.
    /// </summary>
    public static bool CanTellAscent(IReadOnlyList<(double Kilometers, double Ascent, double Value)> runs)
        => Spread(runs.Select(run => run.Ascent)) >= SmallestSpread
            && Spread(runs.Select(run => run.Ascent / run.Kilometers)) >= SmallestSpread;

    /// <returns>Null when there is no single best answer, for example because every run was equally hilly.</returns>
    public static Regression? Fit(IReadOnlyList<(double Kilometers, double Ascent, double Value)> runs)
    {
        double kk = 0, ka = 0, aa = 0, kv = 0, av = 0;
        foreach (var (k, a, v) in runs)
        {
            kk += k * k;
            ka += k * a;
            aa += a * a;
            kv += k * v;
            av += a * v;
        }

        var determinant = (kk * aa) - (ka * ka);
        if (runs.Count < 3 || determinant <= 1e-9 * kk * aa)
        {
            return null;
        }

        var perKilometer = ((kv * aa) - (av * ka)) / determinant;
        var perMeter = ((av * kk) - (kv * ka)) / determinant;
        var variance = runs.Sum(run => Square(run.Value - Predict(run))) / (runs.Count - 2);
        var relative = Math.Sqrt(runs.Average(run => Square((run.Value / Predict(run)) - 1)));
        return new Regression(perKilometer, perMeter, Math.Sqrt(variance * kk / determinant), relative);

        double Predict((double Kilometers, double Ascent, double Value) run)
            => (perKilometer * run.Kilometers) + (perMeter * run.Ascent);
    }

    /// <returns>The standard deviation as a share of the average. Not a number when everything is zero.</returns>
    private static double Spread(IEnumerable<double> values)
    {
        var all = values.ToList();
        var average = all.Average();
        return Math.Sqrt(all.Average(value => Square(value - average))) / average;
    }

    private static double Square(double value) => value * value;
}

internal static class Statistics
{
    /// <param name="share">From 0 to 1, so 0.5 is the median.</param>
    public static double Quantile(this IEnumerable<double> values, double share)
    {
        var ordered = values.Order().ToList();
        var position = share * (ordered.Count - 1);
        var below = (int)position;
        var above = Math.Min(below + 1, ordered.Count - 1);
        return ordered[below] + ((ordered[above] - ordered[below]) * (position - below));
    }
}
