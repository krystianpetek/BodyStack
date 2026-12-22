using BodyStack.Server.Domain.Statistics;
using Xunit;

namespace BodyStack.Server.Tests.Domain.Statistics;

public sealed class StatisticsTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);

    [Theory]
    [InlineData(0.95, 1, 12.7062)] // printed tables of the t distribution
    [InlineData(0.95, 10, 2.2281)]
    [InlineData(0.95, 30, 2.0423)]
    [InlineData(0.99, 5, 4.0321)]
    [InlineData(0.99, 120, 2.6174)]
    [InlineData(0.95, 1e6, 1.9600)]
    public void The_t_distribution_matches_the_tables(double confidence, double freedom, double expected)
        => Assert.Equal(expected, StudentT.TwoSided(confidence, freedom), 4);

    [Fact]
    public void Two_groups_of_unequal_size_and_spread_give_welchs_result()
    {
        // Averages 21 and 24, sample variances 2.5 and 40, far enough apart in time to have nothing to do with each other.
        var few = Spread(0, 19, 20, 21, 22, 23);
        var many = Spread(200, 16, 20, 20, 22, 24, 26, 28, 36);
        var (varianceFew, varianceMany) = (2.5 / 5, 264.0 / 7 / 8);
        var freedom = Math.Pow(varianceFew + varianceMany, 2) / ((varianceFew * varianceFew / 4) + (varianceMany * varianceMany / 7));

        var result = GroupComparison.Of(few, many, 0.95);

        Assert.Equal(-3, result.Difference, 10);
        Assert.Equal(StudentT.TwoSided(0.95, freedom) * Math.Sqrt(varianceFew + varianceMany), result.Margin, 10);
        Assert.False(result.IsVisible);
        Assert.Equal(-3, (result.Low + result.High) / 2, 10);
    }

    [Fact]
    public void Neighbours_that_are_alike_make_the_result_less_certain()
    {
        // Ten days up, ten days down, and so on: 200 days that hold far fewer than 200 separate facts.
        var waves = Enumerable.Range(0, 200).Select(i => (Start.AddDays(i), i / 10 % 2 == 0 ? 1.0 : -1.0)).ToList();
        var separate = waves.Select((v, i) => (Start.AddDays(i * 30), v.Item2)).ToList();

        var (_, alike) = DailySeries.Average(waves);
        var (_, unrelated) = DailySeries.Average(separate);

        Assert.Equal(1.0 / 199, unrelated, 10);
        Assert.InRange(alike / unrelated, 3, 8);
    }

    [Fact]
    public void Neighbours_that_differ_do_not_make_the_result_more_certain()
    {
        var zigzag = Enumerable.Range(0, 100).Select(i => (Start.AddDays(i), i % 2 == 0 ? 1.0 : -1.0)).ToList();

        Assert.Equal(1.0 / 99, DailySeries.Average(zigzag).Variance, 10);
    }

    [Fact]
    public void The_weight_of_a_neighbour_falls_with_the_days_between()
    {
        // 2 * (1 - 3/8) * 1 * 2 on top of 1 + 4. The third day is too far away to count.
        var variance = DailySeries.Variance([(Start, 1), (Start.AddDays(3), 2), (Start.AddDays(11), 1)]);

        Assert.Equal(1 + 4 + 1 + 2.5, variance, 10);
    }

    /// <summary>The method on made-up nights without any relation: how often it says "yes" by mistake.</summary>
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.6)] // every night takes over much of the one before
    public void False_answers_are_as_rare_as_promised(double carryOver)
    {
        var random = new Random(20261222);
        const int rounds = 2000;
        var mistakes = 0;
        for (var round = 0; round < rounds; round++)
        {
            var (night, isTired) = (0.0, false);
            var groups = Enumerable.Range(0, 350).Select(i =>
            {
                night = (carryOver * night) + Normal(random);
                // The days in question come in rows as well, which is when neighbours do the most harm.
                isTired = random.NextDouble() < (isTired ? 0.6 : 0.1);
                return (IsTired: isTired, Date: Start.AddDays(i), Value: night);
            }).ToLookup(n => n.IsTired, n => (n.Date, n.Value));
            mistakes += GroupComparison.Of(groups[true].ToList(), groups[false].ToList(), 0.95).IsVisible ? 1 : 0;
        }

        Assert.InRange((double)mistakes / rounds, 0.02, 0.085);
    }

    private static double Normal(Random random)
        => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(Math.Tau * random.NextDouble());

    private static List<(DateOnly, double)> Spread(int from, params double[] values)
        => values.Select((value, i) => (Start.AddDays((from + i) * 30), value)).ToList();
}
