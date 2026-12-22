using BodyStack.Server.Application.Suunto;
using BodyStack.Server.Application.Suunto.Models;
using Xunit;

namespace BodyStack.Server.Tests.Application.Suunto;

public sealed class SuuntoGetWorkoutsUseCaseFilterTests
{
    private static SuuntoWorkout MakeWorkout(long activityId, DateTimeOffset startTime, double? calories = null)
        => new(activityId, startTime, 3600, 5000, 100, 50, calories, null, null, null, null, [], null);

    [Fact]
    public void FilterByDateRange_NoFilter_ReturnsAllWorkouts()
    {
        var workouts = new List<SuuntoWorkout>
        {
            MakeWorkout(1, new DateTimeOffset(2025, 5, 10, 8, 0, 0, TimeSpan.Zero), 300),
            MakeWorkout(2, new DateTimeOffset(2025, 5, 15, 7, 0, 0, TimeSpan.Zero), 200),
        };

        var result = SuuntoGetWorkoutsUseCase.FilterByDateRange(workouts, null, null);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void FilterByDateRange_WithFromAndTo_FiltersCorrectly()
    {
        var workouts = new List<SuuntoWorkout>
        {
            MakeWorkout(1, new DateTimeOffset(2025, 5, 10, 8, 0, 0, TimeSpan.Zero), 300),
            MakeWorkout(2, new DateTimeOffset(2025, 5, 12, 10, 0, 0, TimeSpan.Zero), 500),
            MakeWorkout(3, new DateTimeOffset(2025, 5, 15, 7, 0, 0, TimeSpan.Zero), 200),
        };

        var result = SuuntoGetWorkoutsUseCase.FilterByDateRange(
            workouts, new DateOnly(2025, 5, 11), new DateOnly(2025, 5, 14));

        Assert.Single(result);
        Assert.Equal(500, result[0].Calories);
    }

    [Fact]
    public void FilterByDateRange_WithFromOnly_IncludesFromAndAfter()
    {
        var workouts = new List<SuuntoWorkout>
        {
            MakeWorkout(1, new DateTimeOffset(2025, 5, 10, 8, 0, 0, TimeSpan.Zero), 300),
            MakeWorkout(2, new DateTimeOffset(2025, 5, 12, 10, 0, 0, TimeSpan.Zero), 500),
        };

        var result = SuuntoGetWorkoutsUseCase.FilterByDateRange(
            workouts, new DateOnly(2025, 5, 11), null);

        Assert.Single(result);
        Assert.Equal(500, result[0].Calories);
    }

    [Fact]
    public void FilterByDateRange_WithToOnly_IncludesUpToTo()
    {
        var workouts = new List<SuuntoWorkout>
        {
            MakeWorkout(1, new DateTimeOffset(2025, 5, 10, 8, 0, 0, TimeSpan.Zero), 300),
            MakeWorkout(2, new DateTimeOffset(2025, 5, 15, 7, 0, 0, TimeSpan.Zero), 200),
        };

        var result = SuuntoGetWorkoutsUseCase.FilterByDateRange(
            workouts, null, new DateOnly(2025, 5, 11));

        Assert.Single(result);
        Assert.Equal(300, result[0].Calories);
    }

    [Fact]
    public void FilterByDateRange_ExactBoundaryDate_Included()
    {
        var workouts = new List<SuuntoWorkout>
        {
            MakeWorkout(1, new DateTimeOffset(2025, 5, 11, 8, 0, 0, TimeSpan.Zero), 300),
        };

        var result = SuuntoGetWorkoutsUseCase.FilterByDateRange(
            workouts, new DateOnly(2025, 5, 11), new DateOnly(2025, 5, 11));

        Assert.Single(result);
    }

    [Fact]
    public void FilterByDateRange_EmptyList_ReturnsEmpty()
    {
        var result = SuuntoGetWorkoutsUseCase.FilterByDateRange(
            [], new DateOnly(2025, 5, 1), new DateOnly(2025, 5, 31));

        Assert.Empty(result);
    }

    [Fact]
    public void FilterByDateRange_NoMatch_ReturnsEmpty()
    {
        var workouts = new List<SuuntoWorkout>
        {
            MakeWorkout(1, new DateTimeOffset(2025, 5, 10, 8, 0, 0, TimeSpan.Zero), 300),
        };

        var result = SuuntoGetWorkoutsUseCase.FilterByDateRange(
            workouts, new DateOnly(2025, 6, 1), new DateOnly(2025, 6, 30));

        Assert.Empty(result);
    }
}