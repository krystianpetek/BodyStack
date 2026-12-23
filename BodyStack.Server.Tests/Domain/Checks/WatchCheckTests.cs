using BodyStack.Server.Domain.Checks;
using Xunit;

namespace BodyStack.Server.Tests.Domain.Checks;

public sealed class WatchCheckTests
{
    private static readonly DateOnly Today = new(2026, 6, 30);

    [Theory]
    [InlineData(1.06, WatchAnswer.Difference)]
    [InlineData(0.90, WatchAnswer.Difference)]
    [InlineData(1.00, WatchAnswer.NoDifference)]
    public void A_known_error_of_the_watch_is_found(double error, WatchAnswer expected)
    {
        // The body really burns 2600 kcal and gets 2400, so it loses 200 / 7700 kg a day.
        var check = Run(12, Days(84, eaten: 2400, burned: 2600 * error), Weights(84, perDay: -200.0 / 7700));

        Assert.Equal(expected, check.Answer);
        Assert.InRange(check.Estimate!.Body, 2590, 2610); // the scatter of the weights leaves a little slope of its own
        Assert.InRange(check.Estimate.Excess, error - 1.005, error - 0.995);
        Assert.InRange(check.Estimate.ExcessMargin, 0.005, WatchCheck.MaxMargin);
    }

    [Fact]
    public void The_corrected_line_ends_where_the_weight_does_and_the_watchs_own_does_not()
    {
        var days = Days(84, eaten: 2400, burned: 2600 * 1.06).Where(d => d.Date.DayNumber % 9 != 0);

        var check = Run(12, days, Weights(84, perDay: -200.0 / 7700));

        Assert.Equal(85, check.Line.Count);
        Assert.Equal(check.TrendStart!.Value, check.Line[0].ByWatch, 6);
        Assert.Equal(check.TrendEnd!.Value, check.Line[^1].ByCorrectedWatch!.Value, 6);
        Assert.InRange(check.TrendEnd.Value - check.Line[^1].ByWatch, 1.6, 1.8); // about 2600 * 0.06 * 84 / 7700
        Assert.Equal(84 - check.CompleteDays, check.Line.Count(p => !p.IsKnown));
    }

    [Fact]
    public void Scattered_food_missing_days_and_scattered_weights_each_make_it_less_certain()
    {
        var calm = MarginOf(Days(84, 2400, 2700), Weights(84, 0));

        Assert.True(MarginOf(Days(84, 2400, 2700, scatter: 600), Weights(84, 0)) > calm * 1.5);
        Assert.True(MarginOf(Days(84, 2400, 2700).Where(d => d.Date.DayNumber % 5 < 3), Weights(84, 0)) > calm * 1.1);
        Assert.True(MarginOf(Days(84, 2400, 2700), Weights(84, 0, scatter: 4)) > calm * 1.5);
    }

    [Fact]
    public void A_quick_change_of_weight_is_less_certain_because_a_kilogram_may_be_water()
        => Assert.True(MarginOf(Days(84, 2400, 2700), Weights(84, -0.1)) > MarginOf(Days(84, 2400, 2700), Weights(84, 0)) * 1.5);

    [Fact]
    public void A_short_period_is_too_uncertain()
    {
        var check = Run(3, Days(21, 2400, 2700, scatter: 300), Weights(21, 0, scatter: 1));

        Assert.Equal(WatchAnswer.TooUncertain, check.Answer);
        Assert.True(check.Estimate!.ExcessMargin > WatchCheck.MaxMargin);
        Assert.All(check.Line, point => Assert.Null(point.ByCorrectedWatch));
    }

    /// <summary>
    /// Made-up people whose watch is off by 0, 6 or 12%, with food and water that vary much. A result only appears when
    /// its margin is small, and over 8 weeks that is mostly luck.
    /// </summary>
    [Fact]
    public void Results_hold_the_truth_as_often_as_promised_and_eight_weeks_would_not()
    {
        var (shown, right) = Simulate(8, missing: 0, people: 12_000, check => check.Estimate!.ExcessMargin <= WatchCheck.MaxMargin);
        Assert.True(shown > 50);
        Assert.True((double)right / shown < 0.92, $"{right} of {shown}");
        Assert.Equal(0, Simulate(8, missing: 0, people: 500, HasResult).Shown);

        foreach (var (weeks, missing) in new[] { (12, 0.0), (12, 0.2), (16, 0.0), (16, 0.2) })
        {
            (shown, right) = Simulate(weeks, missing, people: 3000, HasResult);
            Assert.True(shown > 150);
            Assert.True((double)right / shown >= 0.95, $"{weeks} weeks, {missing}: {right} of {shown}");
        }

        static bool HasResult(WatchCheck check) => check.Answer is WatchAnswer.Difference or WatchAnswer.NoDifference;
    }

    private static (int Shown, int Right) Simulate(int weeks, double missing, int people, Func<WatchCheck, bool> isShown)
    {
        const double body = 2600;
        var random = new Random(20261223);
        var (shown, right) = (0, 0);
        for (var person = 0; person < people; person++)
        {
            var error = person % 3 * 0.06;
            var usualFood = 2300 + (400 * random.NextDouble());
            var kilocaloriesPerKilogram = WatchCheck.KilocaloriesPerKilogram * (1 + (0.1 * Normal(random)));
            var (mass, water, appetite) = (75.0, 0.6 * Normal(random), 0.0);
            var days = new List<EnergyDay>();
            var weights = new List<Weighing>();
            for (var date = Today.AddDays(-7 * weeks); date <= Today; date = date.AddDays(1))
            {
                if (random.NextDouble() < 0.85)
                {
                    weights.Add(new(date, mass + water + (0.1 * Normal(random))));
                }

                var burned = body + (250 * Normal(random));
                appetite = (0.2 * appetite) + (Math.Sqrt(0.96) * Normal(random));
                var eaten = usualFood + (450 * appetite);
                if (random.NextDouble() >= missing)
                {
                    days.Add(new(date, (int)eaten, (int)(burned * (1 + error))));
                }

                mass += (eaten - burned) / kilocaloriesPerKilogram;
                water = (0.6 * water) + (0.8 * 0.6 * Normal(random));
            }

            var check = Run(weeks, days, weights);
            if (check.Estimate is { } estimate && isShown(check))
            {
                shown++;
                right += Math.Abs(estimate.Excess - error) <= estimate.ExcessMargin ? 1 : 0;
            }
        }

        return (shown, right);
    }

    private static double Normal(Random random)
        => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(Math.Tau * random.NextDouble());

    [Fact]
    public void Too_little_data_gives_no_estimate_at_all()
    {
        var days = Days(84, 2400, 2700).ToList();
        var weights = Weights(84, 0).ToList();

        Assert.Equal(WatchAnswer.TooFewWeights, Run(12, days, []).Answer);
        Assert.Equal(WatchAnswer.TooFewWeights, Run(12, days, weights.TakeLast(23)).Answer);
        Assert.Equal(WatchAnswer.TooFewWeights, Run(12, days, weights.TakeLast(50)).Answer); // enough, but only from the end
        Assert.Equal(WatchAnswer.TooFewDays, Run(12, days.Take(41), weights).Answer);
        Assert.All(new[] { Run(12, days, []), Run(12, days.Take(41), weights) }, check =>
        {
            Assert.Null(check.Estimate);
            Assert.Empty(check.Line);
        });
        Assert.Equal(WatchAnswer.Difference, Run(12, days.Take(42), weights).Answer);
    }

    [Fact]
    public void Only_the_period_counts()
    {
        var check = Run(3, Days(112, 2400, 2700), Weights(112, 0));

        Assert.Equal((21, 22), (check.CompleteDays, check.Weights.Count));
        Assert.Equal((Today.AddDays(-21), Today), (check.From, check.To));
    }

    private static double MarginOf(IEnumerable<EnergyDay> days, IEnumerable<Weighing> weights) => Run(12, days, weights).Estimate!.ExcessMargin;

    private static WatchCheck Run(int weeks, IEnumerable<EnergyDay> days, IEnumerable<Weighing> weights)
        => WatchCheck.Run(weeks, Today, days, weights);

    private static IEnumerable<EnergyDay> Days(int count, double eaten, double burned, double scatter = 200)
        => Enumerable.Range(1, count).Select(i => Today.AddDays(i - count - 1)).Select((date, i) =>
            new EnergyDay(date, (int)Math.Round(eaten + (scatter * Wobble(i))), (int)Math.Round(burned)));

    private static IEnumerable<Weighing> Weights(int count, double perDay, double scatter = 0.5)
        => Enumerable.Range(0, count + 1).Select(i => new Weighing(Today.AddDays(i - count), 75 + (perDay * i) + (scatter * Wobble(i))));

    /// <summary>Evenly spread between -1 and 1, and the same in every run.</summary>
    private static double Wobble(int i) => (2 * (i * 0.6180339887 % 1)) - 1;
}
