namespace BodyStack.Server.Domain.Statistics;

/// <summary>
/// How uncertain a result is when it was put together from values of many days, and days close to each other are alike.
/// </summary>
/// <remarks>
/// Newey and West (1987) with Bartlett weights, counted in days of the calendar, so that a day without a value leaves a
/// gap instead of moving its neighbours together. See docs/CHECKS.md.
/// </remarks>
public static class DailySeries
{
    /// <summary>Days further apart than this are treated as unrelated. A week also covers a weekly rhythm.</summary>
    public const int RelatedDays = 7;

    /// <param name="pulls">
    /// For every day, how much its distance from what was expected moves the result. Their sum is close to zero.
    /// </param>
    /// <returns>
    /// The variance of the result. Never less than it would be if the days had nothing to do with each other.
    /// </returns>
    public static double Variance(IReadOnlyList<(DateOnly Date, double Pull)> pulls)
    {
        var ordered = pulls.OrderBy(p => p.Date).ToList();
        var separate = ordered.Sum(p => p.Pull * p.Pull);
        var related = separate;
        for (var i = 0; i < ordered.Count; i++)
        {
            for (var j = i + 1; j < ordered.Count; j++)
            {
                var apart = ordered[j].Date.DayNumber - ordered[i].Date.DayNumber;
                if (apart > RelatedDays)
                {
                    break;
                }

                related += 2 * (1 - (apart / (RelatedDays + 1.0))) * ordered[i].Pull * ordered[j].Pull;
            }
        }

        return Math.Max(separate, related);
    }

    /// <summary>The average of the days' values, with its variance.</summary>
    public static (double Average, double Variance) Average(IReadOnlyList<(DateOnly Date, double Value)> values)
    {
        var average = values.Average(v => v.Value);
        return (average, Variance(PullsOnAverage(values, average)));
    }

    /// <summary>With these, the variance of unrelated days is exactly the usual one: the sample variance divided by the count.</summary>
    internal static List<(DateOnly Date, double Pull)> PullsOnAverage(
        IReadOnlyList<(DateOnly Date, double Value)> values, double average, int sign = 1)
    {
        var share = sign / Math.Sqrt((double)values.Count * (values.Count - 1));
        return values.Select(v => (v.Date, (v.Value - average) * share)).ToList();
    }
}
