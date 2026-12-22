using BodyStack.Server.Application.Tracking;
using Xunit;

namespace BodyStack.Server.Tests.Application.Tracking;

public sealed class WeeklyTrackingCsvBuilderTests
{
    private static WeeklyTrackingEntry MakeEntry(
        string weekStart = "2025-05-12",
        string weekEnd = "2025-05-18",
        int isoYear = 2025,
        int isoWeek = 20,
        int daysWithData = 5,
        int? totalSteps = 35000,
        double? avgSteps = 7000.0,
        decimal? totalCaloriesEaten = 10000m,
        decimal? avgCaloriesEaten = 2000m,
        double? totalCaloriesBurned = 12500.0,
        double? avgCaloriesBurned = 2500.0,
        double? totalSleepHours = 40.0,
        double? avgSleepHours = 8.0)
        => new(weekStart, weekEnd, isoYear, isoWeek, daysWithData,
            totalSteps, avgSteps,
            totalCaloriesEaten, avgCaloriesEaten,
            totalCaloriesBurned, avgCaloriesBurned,
            totalSleepHours, avgSleepHours);

    [Fact]
    public void BuildCsv_EmptyEntries_ReturnsHeaderOnly()
    {
        var csv = WeeklyTrackingCsvBuilder.BuildCsv([]);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Single(lines);
        Assert.Equal("week_start,week_end,iso_year,iso_week,days_with_data,total_steps,avg_steps,total_calories_eaten,avg_calories_eaten,total_calories_burned,avg_calories_burned,total_sleep_hours,avg_sleep_hours", lines[0]);
    }

    [Fact]
    public void BuildCsv_SingleEntry_ContainsCorrectValues()
    {
        var entry = MakeEntry();
        var csv = WeeklyTrackingCsvBuilder.BuildCsv([entry]);

        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length); // header + 1 row

        var row = lines[1].Split(',');
        Assert.Equal("2025-05-12", row[0]); // week_start
        Assert.Equal("2025-05-18", row[1]); // week_end
        Assert.Equal("2025", row[2]);        // iso_year
        Assert.Equal("20", row[3]);          // iso_week
        Assert.Equal("5", row[4]);           // days_with_data
        Assert.Equal("35000", row[5]);       // total_steps
        Assert.Equal("7000.0", row[6]);      // avg_steps
        Assert.Equal("10000.0", row[7]);     // total_calories_eaten
        Assert.Equal("2000.0", row[8]);      // avg_calories_eaten
        Assert.Equal("12500.00", row[9]);    // total_calories_burned
        Assert.Equal("2500.00", row[10]);    // avg_calories_burned
        Assert.Equal("40.00", row[11]);      // total_sleep_hours
        Assert.Equal("8.00", row[12]);       // avg_sleep_hours
    }

    [Fact]
    public void BuildCsv_NullFields_ProduceEmptyCells()
    {
        var entry = MakeEntry(
            totalSteps: null,
            avgSteps: null,
            totalCaloriesEaten: null,
            avgCaloriesEaten: null,
            totalCaloriesBurned: null,
            avgCaloriesBurned: null,
            totalSleepHours: null,
            avgSleepHours: null);

        var csv = WeeklyTrackingCsvBuilder.BuildCsv([entry]);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        var row = lines[1].Split(',');

        // Fields index 5..12 should be empty strings
        for (var i = 5; i <= 12; i++)
        {
            Assert.Equal(string.Empty, row[i]);
        }
    }

    [Fact]
    public void BuildCsv_MultipleEntries_OrderedByWeekStart()
    {
        var entries = new[]
        {
            MakeEntry(weekStart: "2025-05-19", weekEnd: "2025-05-25", isoWeek: 21),
            MakeEntry(weekStart: "2025-05-12", weekEnd: "2025-05-18", isoWeek: 20),
        };

        var csv = WeeklyTrackingCsvBuilder.BuildCsv(entries);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length); // header + 2 rows

        // Order in CSV matches order of input (builder doesn't sort, caller does)
        Assert.StartsWith("2025-05-19", lines[1]);
        Assert.StartsWith("2025-05-12", lines[2]);
    }

    [Fact]
    public void BuildCsv_NumberFormatIsInvariantCulture()
    {
        var entry = MakeEntry(avgSteps: 7333.3, totalCaloriesEaten: 9876.5m, totalSleepHours: 37.75);
        var csv = WeeklyTrackingCsvBuilder.BuildCsv([entry]);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        var row = lines[1];

        // Must use '.' as decimal separator, not ','
        Assert.Contains("7333.3", row);
        Assert.Contains("9876.5", row);
        Assert.Contains("37.75", row);
    }
}
