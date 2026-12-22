using BodyStack.Server.Api;
using Xunit;
using static BodyStack.Server.Tests.Domain.WatchDataBuilder;

namespace BodyStack.Server.Tests.Api;

public sealed class WorkoutFilterTests
{
    [Fact]
    public void Workouts_are_filtered_by_the_persons_own_dates_newest_first()
    {
        var workouts = new[]
        {
            Workout(At("2025-05-10 23:59"), 60, 300, "before"),
            Workout(At("2025-05-11 00:01"), 60, 300, "first"), // still 10 May in UTC
            Workout(At("2025-05-14 23:59"), 60, 300, "last"),
            Workout(At("2025-05-15 00:00"), 60, 300, "after"),
        };

        var filtered = SuuntoEndpoints.FilterByDateRange(workouts, Warsaw, new(2025, 5, 11), new(2025, 5, 14));

        Assert.Equal(["last", "first"], filtered.Select(w => w.Id));
    }
}
