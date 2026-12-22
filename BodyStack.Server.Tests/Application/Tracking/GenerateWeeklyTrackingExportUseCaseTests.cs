using BodyStack.Server.Application.Tracking;
using Xunit;

namespace BodyStack.Server.Tests.Application.Tracking;

public sealed class GenerateWeeklyTrackingExportUseCaseTests
{
    // Helper to create a DailyTrackingEntry with a given date and optional fields
    private static DailyTrackingEntry Day(string date, int? steps = null, decimal? calories = null, double? burned = null, double? sleep = null)
        => new(date, steps, calories, burned, sleep, null, null);

    // --- SnapToMonday / SnapToSunday ---

    [Theory]
    [InlineData("2025-05-12", "2025-05-12")] // already Monday
    [InlineData("2025-05-14", "2025-05-12")] // Wednesday → snap to Mon
    [InlineData("2025-05-18", "2025-05-12")] // Sunday → snap to Mon of same week
    [InlineData("2024-12-30", "2024-12-30")] // 2024-12-30 is Monday (ISO W01 2025)
    [InlineData("2025-01-01", "2024-12-30")] // Wednesday in ISO W01 2025 → snap to Mon 2024-12-30
    public void SnapToMonday_CorrectResult(string input, string expected)
    {
        var date = DateOnly.ParseExact(input, "yyyy-MM-dd");
        var result = GenerateWeeklyTrackingExportUseCase.SnapToMonday(date);
        Assert.Equal(expected, result.ToString("yyyy-MM-dd"));
    }

    [Theory]
    [InlineData("2025-05-18", "2025-05-18")] // already Sunday
    [InlineData("2025-05-12", "2025-05-18")] // Monday → snap to Sun
    [InlineData("2025-05-14", "2025-05-18")] // Wednesday → snap to Sun
    [InlineData("2025-01-05", "2025-01-05")] // Sunday of ISO W01 2025
    [InlineData("2024-12-30", "2025-01-05")] // Monday of ISO W01 2025 → Sun
    public void SnapToSunday_CorrectResult(string input, string expected)
    {
        var date = DateOnly.ParseExact(input, "yyyy-MM-dd");
        var result = GenerateWeeklyTrackingExportUseCase.SnapToSunday(date);
        Assert.Equal(expected, result.ToString("yyyy-MM-dd"));
    }

    // --- AggregateByIsoWeek ---

    [Fact]
    public void AggregateByIsoWeek_EmptyInput_ReturnsEmpty()
    {
        var result = GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek([]);
        Assert.Empty(result);
    }

    [Fact]
    public void AggregateByIsoWeek_SingleWeek_ReturnsSingleEntry()
    {
        var days = new[]
        {
            Day("2025-05-12", steps: 5000, calories: 2000m, burned: 2500.0, sleep: 8.0),
            Day("2025-05-13", steps: 6000, calories: 1800m, burned: 2400.0, sleep: 7.5),
            Day("2025-05-14", steps: 7000, calories: 2200m, burned: 2600.0, sleep: 7.0),
        };

        var result = GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek(days);

        Assert.Single(result);
        var week = result[0];
        Assert.Equal("2025-05-12", week.WeekStart);
        Assert.Equal("2025-05-18", week.WeekEnd);
        Assert.Equal(2025, week.IsoYear);
        Assert.Equal(20, week.IsoWeek);
        Assert.Equal(3, week.DaysWithData);

        // Steps
        Assert.Equal(18000, week.TotalSteps);
        Assert.Equal(18000.0 / 3, week.AvgSteps);

        // Calories eaten
        Assert.Equal(6000m, week.TotalCaloriesEaten);
        Assert.Equal(2000m, week.AvgCaloriesEaten);

        // Calories burned
        Assert.Equal(7500.0, week.TotalCaloriesBurned!.Value, precision: 6);
        Assert.Equal(2500.0, week.AvgCaloriesBurned!.Value, precision: 6);

        // Sleep
        Assert.Equal(22.5, week.TotalSleepHours!.Value, precision: 6);
        Assert.Equal(22.5 / 3, week.AvgSleepHours!.Value, precision: 6);
    }

    [Fact]
    public void AggregateByIsoWeek_TwoWeeks_ReturnsTwoEntries()
    {
        var days = new[]
        {
            Day("2025-05-12", steps: 5000),   // W20 Mon
            Day("2025-05-19", steps: 8000),   // W21 Mon
        };

        var result = GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek(days);

        Assert.Equal(2, result.Count);
        Assert.Equal(20, result[0].IsoWeek);
        Assert.Equal(21, result[1].IsoWeek);
    }

    [Fact]
    public void AggregateByIsoWeek_DaysWithData_CountsOnlyDaysWithAnyField()
    {
        var days = new[]
        {
            Day("2025-05-12", steps: 5000),          // has steps
            Day("2025-05-13", calories: 2000m),       // has calories
            Day("2025-05-14"),                         // no fields
            Day("2025-05-15", sleep: 8.0),            // has sleep
            Day("2025-05-16"),                         // no fields
        };

        var result = GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek(days);

        Assert.Single(result);
        Assert.Equal(3, result[0].DaysWithData); // 3 days with at least one non-null field
    }

    [Fact]
    public void AggregateByIsoWeek_AveragesUseDaysWithFieldNotTotal()
    {
        // Only 2 days have steps, averages should divide by 2 not by 7
        var days = new[]
        {
            Day("2025-05-12", steps: 4000),
            Day("2025-05-13", steps: 6000),
            Day("2025-05-14"),  // no steps
            Day("2025-05-15"),  // no steps
        };

        var result = GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek(days);

        Assert.Single(result);
        Assert.Equal(10000, result[0].TotalSteps);
        Assert.Equal(5000.0, result[0].AvgSteps!.Value, precision: 6); // 10000 / 2, not /7
    }

    [Fact]
    public void AggregateByIsoWeek_NullFields_ReturnNullAggregates()
    {
        // All days have only steps, no calories/burned/sleep
        var days = new[]
        {
            Day("2025-05-12", steps: 5000),
            Day("2025-05-13", steps: 3000),
        };

        var result = GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek(days);

        Assert.Single(result);
        Assert.Null(result[0].TotalCaloriesEaten);
        Assert.Null(result[0].AvgCaloriesEaten);
        Assert.Null(result[0].TotalCaloriesBurned);
        Assert.Null(result[0].AvgCaloriesBurned);
        Assert.Null(result[0].TotalSleepHours);
        Assert.Null(result[0].AvgSleepHours);
    }

    [Fact]
    public void AggregateByIsoWeek_YearBoundary_ISO2025W01()
    {
        // 2024-12-30 to 2025-01-05 is ISO week 2025-W01
        var days = new[]
        {
            Day("2024-12-30", steps: 4000), // Monday ISO W01 2025
            Day("2024-12-31", steps: 5000),
            Day("2025-01-01", steps: 6000),
            Day("2025-01-05", steps: 7000), // Sunday ISO W01 2025
        };

        var result = GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek(days);

        Assert.Single(result);
        var week = result[0];
        Assert.Equal(2025, week.IsoYear);
        Assert.Equal(1, week.IsoWeek);
        Assert.Equal("2024-12-30", week.WeekStart);
        Assert.Equal("2025-01-05", week.WeekEnd);
        Assert.Equal(22000, week.TotalSteps);
    }

    [Fact]
    public void AggregateByIsoWeek_ResultsOrderedByWeekStart()
    {
        var days = new[]
        {
            Day("2025-05-19", steps: 1000), // W21
            Day("2025-05-12", steps: 2000), // W20
            Day("2025-05-05", steps: 3000), // W19
        };

        var result = GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek(days);

        Assert.Equal(3, result.Count);
        Assert.Equal(19, result[0].IsoWeek);
        Assert.Equal(20, result[1].IsoWeek);
        Assert.Equal(21, result[2].IsoWeek);
    }

    [Fact]
    public void AggregateByIsoWeek_WeekWithOnlyNullFields_DaysWithDataIsZero()
    {
        var days = new[]
        {
            Day("2025-05-12"), // no fields at all
            Day("2025-05-13"), // no fields at all
        };

        var result = GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek(days);

        Assert.Single(result);
        Assert.Equal(0, result[0].DaysWithData);
        Assert.Null(result[0].TotalSteps);
        Assert.Null(result[0].AvgSteps);
    }

    [Fact]
    public void AggregateByIsoWeek_CurrentAndIncompleteDays_AreLeftOutOfAverages()
    {
        var days = new[]
        {
            Day("2025-05-12", steps: 6000, calories: 2000m, burned: 2500),
            Day("2025-05-13", steps: 4000, burned: 2300) with { IsComplete = false },
            Day("2025-05-14", steps: 100, calories: 300m, burned: 900) with { IsComplete = false, IsCurrent = true },
        };

        var week = Assert.Single(GenerateWeeklyTrackingExportUseCase.AggregateByIsoWeek(days));

        Assert.Equal(5000, week.AvgSteps);
        Assert.Equal(2000m, week.AvgCaloriesEaten);
        Assert.Equal(2500, week.AvgCaloriesBurned);
        Assert.Equal(10100, week.TotalSteps);
    }
}
