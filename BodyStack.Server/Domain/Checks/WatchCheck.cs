using BodyStack.Server.Domain.Statistics;

namespace BodyStack.Server.Domain.Checks;

public enum WatchAnswer
{
    /// <summary>The watch shows more or less than the weight implies, by more than the uncertainty.</summary>
    Difference,

    /// <summary>What the watch shows fits the weight, within the uncertainty.</summary>
    NoDifference,

    /// <summary>The uncertainty is too large to say anything useful, or the period is too short to know how large it is.</summary>
    TooUncertain,

    TooFewWeights,

    TooFewDays,
}

/// <summary>A complete day.</summary>
public readonly record struct EnergyDay(DateOnly Date, int Eaten, int Burned);

/// <param name="Date">The weight is the one of the morning.</param>
public readonly record struct Weighing(DateOnly Date, double Kilograms);

/// <summary>What the weight would be on a morning if it followed the watch.</summary>
/// <param name="ByCorrectedWatch">The same with the burned energy corrected. Null when there is nothing to correct.</param>
/// <param name="IsKnown">False when the day before was not complete. Its balance is then the average of the others.</param>
public readonly record struct WatchLinePoint(DateOnly Date, double ByWatch, double? ByCorrectedWatch, bool IsKnown);

/// <param name="Watch">Burned energy a day as the watch shows it, in kcal.</param>
/// <param name="Body">Burned energy a day that follows from the food and the change of weight, in kcal.</param>
/// <param name="BodyMargin">How far <paramref name="Body"/> can be off, in kcal.</param>
/// <param name="Excess">How much more the watch shows, as a share of <paramref name="Body"/>. Negative when it shows less.</param>
/// <param name="ExcessMargin">How far <paramref name="Excess"/> can be off.</param>
public sealed record WatchEstimate(double Watch, double Body, double BodyMargin, double Excess, double ExcessMargin);

/// <summary>
/// Compares the burned energy from the watch with the energy that must have been burned for the weight to change as it
/// did. Used only to judge the watch: no other number in the app is ever corrected with it. The method and its limits
/// are described in docs/CHECKS.md.
/// </summary>
/// <param name="From">The first morning of the period.</param>
/// <param name="To">The last morning. The last day that counts is the one before.</param>
/// <param name="TrendStart">The straight line through the weights, in kilograms on the first and the last morning.</param>
/// <param name="Estimate">Null when there is too little to work it out from.</param>
public sealed record WatchCheck(
    int Weeks,
    DateOnly From,
    DateOnly To,
    WatchAnswer Answer,
    int CompleteDays,
    IReadOnlyList<Weighing> Weights,
    double? TrendStart,
    double? TrendEnd,
    WatchEstimate? Estimate,
    IReadOnlyList<WatchLinePoint> Line)
{
    public static readonly IReadOnlyList<int> Periods = [3, 8, 12, 16];

    /// <summary>Energy in a kilogram of body weight, about 32.2 MJ. A common rule, true for average fat loss (Hall 2008).</summary>
    public const double KilocaloriesPerKilogram = 7700;

    /// <summary>
    /// The rule fits lean people and quick changes less well, because muscle and water hold much less energy than fat.
    /// So the energy of a kilogram is taken to be uncertain by this share (one standard deviation).
    /// </summary>
    public const double UncertaintyOfKilogram = 0.15;

    /// <summary>A result less exact than this says nothing useful about a watch.</summary>
    public const double MaxMargin = 0.05;

    /// <summary>
    /// Over a shorter period, the margin gets small enough mostly when it was underestimated by luck. The result would
    /// then be wrong much more often than it says, so there is none. A test shows this with made-up people.
    /// </summary>
    public const int ReliableWeeks = 12;

    private const double Confidence = 0.95;

    /// <summary>On average, somebody who weighs themselves less often leaves too little to draw a line through.</summary>
    public const int NeededWeightsPerWeek = 2;

    public int Days => Weeks * 7;

    public int NeededWeights => Weeks * NeededWeightsPerWeek;

    /// <summary>With fewer, the days without data could change the averages too much.</summary>
    public int NeededDays => (Days + 1) / 2;

    /// <param name="days">Only complete days. Those outside the period do not count.</param>
    public static WatchCheck Run(int weeks, DateOnly today, IEnumerable<EnergyDay> days, IEnumerable<Weighing> weights)
    {
        var from = today.AddDays(-7 * weeks);
        var energy = days.Where(d => d.Date >= from && d.Date < today).OrderBy(d => d.Date).ToList();
        var weighings = weights.Where(w => w.Date >= from && w.Date <= today).OrderBy(w => w.Date).ToList();
        var result = new WatchCheck(weeks, from, today, WatchAnswer.TooFewWeights, energy.Count, weighings, null, null, null, []);

        // Weights from one end of the period would say nothing about the rest of it.
        if (weighings.Count < result.NeededWeights
            || weighings[^1].Date.DayNumber - weighings[0].Date.DayNumber < result.Days * 2 / 3)
        {
            return result;
        }

        var trend = Trend.Through(weighings);
        result = result with { TrendStart = trend.At(from), TrendEnd = trend.At(today) };
        if (energy.Count < result.NeededDays)
        {
            return result with { Answer = WatchAnswer.TooFewDays };
        }

        if (EstimateFrom(energy, trend, result.Days, weighings.Count) is not { } estimate)
        {
            return result with { Answer = WatchAnswer.TooUncertain };
        }

        var answer = weeks < ReliableWeeks || estimate.ExcessMargin > MaxMargin ? WatchAnswer.TooUncertain
            : Math.Abs(estimate.Excess) > estimate.ExcessMargin ? WatchAnswer.Difference
            : WatchAnswer.NoDifference;
        double? correction = answer == WatchAnswer.Difference ? 1 / (1 + estimate.Excess) : null;
        return result with { Answer = answer, Estimate = estimate, Line = DrawLine(result, energy, correction) };
    }

    /// <returns>Null when the numbers contradict each other so much that no energy is left to have been burned.</returns>
    private static WatchEstimate? EstimateFrom(List<EnergyDay> energy, Trend trend, int allDays, int weights)
    {
        var (eaten, eatenVariance) = DailySeries.Average(energy.Select(d => (d.Date, (double)d.Eaten)).ToList());
        var (watch, watchVariance) = DailySeries.Average(energy.Select(d => (d.Date, (double)d.Burned)).ToList());

        // What the watch showed is known exactly. Only the days without data could have changed its average. What was
        // eaten is never known exactly, so for food the whole scatter counts, also when no day is missing.
        watchVariance *= 1 - ((double)energy.Count / allDays);

        var stored = KilocaloriesPerKilogram * trend.PerDay;
        var body = eaten - stored;
        if (body <= 0)
        {
            return null;
        }

        var bodyVariance = eatenVariance
            + (KilocaloriesPerKilogram * KilocaloriesPerKilogram * trend.PerDayVariance)
            + Math.Pow(UncertaintyOfKilogram * stored, 2);
        var ratio = watch / body;
        var ratioVariance = (watchVariance + (ratio * ratio * bodyVariance)) / (body * body);
        var width = StudentT.TwoSided(Confidence, Math.Min(weights - 2, energy.Count - 1));

        return new WatchEstimate(watch, body, width * Math.Sqrt(bodyVariance), ratio - 1, width * Math.Sqrt(ratioVariance));
    }

    /// <summary>Starts where the trend of the weights starts, and adds up the balance of every day from there.</summary>
    private static List<WatchLinePoint> DrawLine(WatchCheck check, List<EnergyDay> energy, double? correction)
    {
        var byDate = energy.ToDictionary(d => d.Date);
        var averageEaten = energy.Average(d => (double)d.Eaten);
        var averageBurned = energy.Average(d => (double)d.Burned);

        var (byWatch, corrected) = (check.TrendStart!.Value, check.TrendStart!.Value);
        var line = new List<WatchLinePoint> { new(check.From, byWatch, correction is null ? null : corrected, true) };
        for (var date = check.From; date < check.To; date = date.AddDays(1))
        {
            var isKnown = byDate.TryGetValue(date, out var day);
            var (eaten, burned) = isKnown ? (day.Eaten, day.Burned) : (averageEaten, averageBurned);
            byWatch += (eaten - burned) / KilocaloriesPerKilogram;
            corrected += (eaten - (burned * (correction ?? 1))) / KilocaloriesPerKilogram;
            line.Add(new WatchLinePoint(date.AddDays(1), byWatch, correction is null ? null : corrected, isKnown));
        }

        return line;
    }

    /// <summary>The straight line that fits the weights best.</summary>
    private sealed record Trend(double MiddleDay, double Average, double PerDay, double PerDayVariance)
    {
        public double At(DateOnly date) => Average + (PerDay * (date.DayNumber - MiddleDay));

        public static Trend Through(List<Weighing> weights)
        {
            var middle = weights.Average(w => (double)w.Date.DayNumber);
            var average = weights.Average(w => w.Kilograms);
            var width = weights.Sum(w => Math.Pow(w.Date.DayNumber - middle, 2));
            var perDay = weights.Sum(w => (w.Date.DayNumber - middle) * (w.Kilograms - average)) / width;

            // Water comes and goes over several days, so one weight says something about the next one.
            var known = Math.Sqrt(weights.Count / (weights.Count - 2.0)) / width;
            var pulls = weights.Select(w =>
            {
                var fromMiddle = w.Date.DayNumber - middle;
                return (w.Date, known * fromMiddle * (w.Kilograms - average - (perDay * fromMiddle)));
            }).ToList();
            return new Trend(middle, average, perDay, DailySeries.Variance(pulls));
        }
    }
}
