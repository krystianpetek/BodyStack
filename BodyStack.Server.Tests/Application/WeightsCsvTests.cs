using BodyStack.Server.Application.Weights;
using Xunit;

namespace BodyStack.Server.Tests.Application;

public sealed class WeightsCsvTests
{
    private static readonly DateOnly Today = new(2026, 5, 31);
    private static readonly DateOnly Date = new(2026, 5, 4);

    [Theory]
    [InlineData("2026-05-04,74.5")]
    [InlineData("2026-05-04;74,5")]
    [InlineData("2026-05-04\t74.50")]
    [InlineData("04.05.2026;74,5 kg")]
    [InlineData("2026-05-04,74,5")]
    [InlineData("\"2026-05-04\",\"74,5\"")]
    [InlineData("2026-05-04 07:12:00;74.5")]
    [InlineData("2026-05-04T07:12:00;74.5")]
    [InlineData("\uFEFFDate,Weight\r\n2026-05-04,74.5\r\n")]
    [InlineData("Data;Waga (kg)\n4.5.2026;74,5\n\n")]
    [InlineData("note,weight kg,date\nfine,74.5,2026-05-04")]
    [InlineData("date,weight\n2026-05-04,74,5")]
    public void A_weight_is_read_however_the_file_was_saved(string text)
    {
        var result = WeightsCsv.Parse(text, Today);

        Assert.Equal(74.5m, Assert.Single(result.Weights, weight => weight.Key == Date).Value);
        Assert.Empty(result.SkippedLines);
    }

    [Theory]
    [InlineData("2026-06-01,74.5")] // tomorrow
    [InlineData("2026-05-04,745")]
    [InlineData("2026-05-04,-74.5")]
    [InlineData("2026-05-04,")]
    [InlineData("2026-05-04")]
    [InlineData("2026-13-04,74.5")]
    [InlineData("1999-05-04,74.5")]
    [InlineData("hello")]
    [InlineData("date,weight (lbs)")]
    public void A_line_that_makes_no_sense_is_skipped_and_named(string line)
    {
        var result = WeightsCsv.Parse($"2026-05-03,74\n{line}", Today);

        Assert.Equal([new DateOnly(2026, 5, 3)], result.Weights.Keys);
        Assert.Equal([2], result.SkippedLines);
    }

    [Fact]
    public void The_last_weight_of_a_day_wins()
        => Assert.Equal(75, Assert.Single(WeightsCsv.Parse("2026-05-04,74\n2026-05-04,75", Today).Weights).Value);

    [Theory]
    [InlineData("")]
    [InlineData("date,weight")]
    public void A_file_without_weights_gives_none(string text)
        => Assert.Empty(WeightsCsv.Parse(text, Today).Weights);
}
