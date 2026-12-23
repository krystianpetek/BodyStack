using BodyStack.Server.Application.Weights;
using BodyStack.Server.Domain.Exceptions;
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
    [InlineData("Date,Weight (lb),Weight (kg)\n2026-05-04,164.2,74.5")]
    [InlineData("Date,Weight kg,Muscle mass (lb),Protein (g)\n2026-05-04,74.5,110,95")]
    [InlineData("Date,BMI (kg/m2),Muscle mass (kg),Weight (kg)\n2026-05-04,23.5,35,74.5")]
    [InlineData("Data;Masa mięśni;Waga;Białko (g)\n2026-05-04;35;74,5;95")]
    [InlineData("Date,Weight,Note\n2026-05-04,74.5,1st day in St. Moritz")]
    [InlineData("date,WeightKg\n2026-05-04,74.5")]
    [InlineData("#,Date,Weight\n1,2026-05-04,74.5")]
    [InlineData("#,Date,kg\n1,2026-05-04,74.5")]
    [InlineData("Date,Weight,Note\n2026-05-04,74.5,G")]
    [InlineData("Date,Weight,G\n2026-05-04,74.5,x")]
    [InlineData("Date,Weight,Note\n2026-05-04,74.5,run #3")]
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
    public void A_line_that_makes_no_sense_is_skipped_and_named(string line)
    {
        var result = WeightsCsv.Parse($"2026-05-03,74\n{line}", Today);

        Assert.Equal([new DateOnly(2026, 5, 3)], result.Weights.Keys);
        Assert.Equal([2], result.SkippedLines);
    }

    /// <summary>165.2 lb would be a believable weight in kilograms.</summary>
    [Theory]
    [InlineData("Date,Weight (lbs)\n2026-05-04,165.2")]
    [InlineData("Weight [LB];Date\n165.2;2026-05-04")]
    [InlineData("date,weight_lb\n2026-05-04,165.2")]
    [InlineData("date,WeightLbs\n2026-05-04,165.2")]
    [InlineData("date,weightlbs\n2026-05-04,165.2")]
    [InlineData("Date,Pounds\n2026-05-04,165.2")]
    [InlineData("Data;Waga (funty)\n04.05.2026;165,2")]
    [InlineData("Date,Weight (st)\n2026-05-04,26.1")]
    [InlineData("Date,Weight in stones\n2026-05-04,26.1")]
    [InlineData("Date,Weight (g)\n2026-05-04,74500")]
    [InlineData("Data;Waga w gramach\n2026-05-04;74500")]
    [InlineData("Date,体重 (斤)\n2026-05-04,149")]
    [InlineData("Time,lbs\n2026-05-04,165.2")]
    [InlineData("My weight in pounds\nDate,Weight\n2026-05-04,165.2")]
    [InlineData("My weights\n\nDate,Weight (lbs)\n2026-05-04,165.2")]
    [InlineData("Date,Weight\n,(lbs)\n2026-05-04,165.2")]
    [InlineData("Date,Weight,Unit\n2026-05-04,165.2,lb")]
    [InlineData("Date,Weight,Fat mass (lb)\n2026-05-04,165.2,30")]
    [InlineData("Date,Weight (lb),Muscle mass (kg)\n2026-05-04,165.2,35")]
    [InlineData("Date,Weight (lb),BMI (kg/m2)\n2026-05-04,165.2,23.5")]
    [InlineData("2026-05-04,165.2 lb")]
    [InlineData("2026-05-03,74\ndate,weight (lbs)\n2026-05-04,165.2")]
    [InlineData("Date,Weight (#)\n2026-05-04,165.2")]
    [InlineData("Date,Weight #\n2026-05-04,165.2")]
    [InlineData("Date,#\n2026-05-04,165.2")]
    [InlineData("Date,Weight\n,(#)\n2026-05-04,165.2")]
    [InlineData("2026-05-04,165.2#")]
    [InlineData("Date,Weight,Unit\n2026-05-04,165.2,#")]
    [InlineData("Datum;Gewicht (Pfund)\n04.05.2026;149")]
    [InlineData("Fecha;Peso (libras)\n2026-05-04;165,2")]
    [InlineData("Date,Weight,Unit\n2026-05-04,149,Pfund")]
    public void A_file_in_another_unit_is_refused_wherever_it_says_so(string text)
        => Assert.Throws<WeightsInOtherUnitException>(() => WeightsCsv.Parse(text, Today));

    [Theory]
    [InlineData("1")]
    [InlineData("1st!")]
    [InlineData("x")]
    [InlineData("X")]
    [InlineData(" ")]
    [InlineData("weight")]
    public async Task A_very_long_field_is_read_quickly(string piece)
    {
        var field = string.Concat(Enumerable.Repeat(piece, 250_000 / piece.Length));

        var reading = Task.Run(() => WeightsCsv.Parse($"2026-05-03,74\n2026-05-04,{field},{field}", Today));

        // Other tests keep the processors busy too, so this leaves plenty of time. Before, the digits took two minutes.
        Assert.Equal([2], (await reading.WaitAsync(TimeSpan.FromSeconds(10))).SkippedLines);
    }

    /// <summary>"G" can be any note, so it says nothing about the other lines.</summary>
    [Theory]
    [InlineData("n/a,74.5,G")]
    [InlineData("2026-05-05,74500,g")]
    public void A_note_that_is_only_a_g_does_not_refuse_the_file(string line)
    {
        var result = WeightsCsv.Parse($"Date,Weight,Note\n2026-05-04,74.5,\n{line}", Today);

        Assert.Equal([Date], result.Weights.Keys);
        Assert.Equal([3], result.SkippedLines);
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
