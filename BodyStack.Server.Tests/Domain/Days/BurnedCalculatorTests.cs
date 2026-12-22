using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;
using Xunit;
using static BodyStack.Server.Tests.Domain.WatchDataBuilder;

namespace BodyStack.Server.Tests.Domain.Days;

public sealed class BurnedCalculatorTests
{
    private const double RestingPerDay = 2400;

    private static readonly TimeRange Day = DayCalendar.RangeOf(new DateOnly(2025, 5, 12), Warsaw);

    [Fact]
    public void Without_workouts_burned_is_resting_energy_plus_samples()
    {
        var burned = Calculate(Samples(At("2025-05-12 08:00"), At("2025-05-12 10:00")));

        Assert.Equal(2400, burned.Resting);
        Assert.Equal(120, burned.DailyMovement);
        Assert.Empty(burned.Workouts);
        Assert.Equal(2520, burned.Kilocalories);
    }

    [Fact]
    public void During_a_workout_only_the_workout_counts()
    {
        var burned = Calculate(
            Samples(At("2025-05-12 08:00"), At("2025-05-12 10:00")),
            Workout(At("2025-05-12 08:30"), minutes: 60, kilocalories: 500));

        Assert.Equal(2300, burned.Resting); // 23 hours outside the workout
        Assert.Equal(60, burned.DailyMovement); // 6 of the 12 samples
        Assert.Equal(500, Assert.Single(burned.Workouts).Kilocalories);
        Assert.Equal(2860, burned.Kilocalories);
    }

    [Fact]
    public void A_sample_partly_covered_by_a_workout_is_split()
    {
        // The workout covers the last 4 minutes of the first sample and the first 3 minutes of the third.
        var burned = Calculate(
            Samples(At("2025-05-12 08:00"), At("2025-05-12 08:30"), kilocalories: 100),
            Workout(At("2025-05-12 08:06"), minutes: 17, kilocalories: 200));

        Assert.Equal(60 + 70, burned.DailyMovement);
        Assert.Equal(200, burned.Workouts[0].Kilocalories);
    }

    [Fact]
    public void A_workout_without_calories_leaves_samples_and_resting_energy_in_place()
    {
        var burned = Calculate(
            Samples(At("2025-05-12 08:00"), At("2025-05-12 09:00")),
            Workout(At("2025-05-12 08:00"), minutes: 60, kilocalories: null));

        Assert.Equal(2400, burned.Resting);
        Assert.Equal(60, burned.DailyMovement);
        Assert.Equal(0, Assert.Single(burned.Workouts).Kilocalories);
    }

    [Fact]
    public void Where_workouts_overlap_the_more_intense_one_counts()
    {
        // 08:00-09:00 at 300 kcal/h and 08:30-09:30 at 600 kcal/h: the shared half hour goes to the second.
        var burned = Calculate(
            Samples(At("2025-05-12 08:00"), At("2025-05-12 10:00")),
            Workout(At("2025-05-12 08:00"), minutes: 60, kilocalories: 300, id: "easy"),
            Workout(At("2025-05-12 08:30"), minutes: 60, kilocalories: 600, id: "hard"));

        Assert.Equal(150, burned.Workouts.Single(w => w.Workout.Id == "easy").Kilocalories);
        Assert.Equal(600, burned.Workouts.Single(w => w.Workout.Id == "hard").Kilocalories);
        Assert.Equal(30, burned.DailyMovement);
        Assert.Equal(2250, burned.Resting); // 1.5 hours of workouts, not 2
    }

    [Fact]
    public void A_workout_recorded_twice_counts_once()
    {
        var burned = Calculate(
            [],
            Workout(At("2025-05-12 08:00"), minutes: 60, kilocalories: 500, id: "watch"),
            Workout(At("2025-05-12 08:00"), minutes: 60, kilocalories: 500, id: "phone"));

        Assert.Equal(500, burned.Workouts.Sum(w => w.Kilocalories));
        Assert.Equal(2300, burned.Resting);
    }

    [Fact]
    public void A_workout_across_midnight_is_shared_between_both_days()
    {
        // 23:40 to 00:40, so a third belongs to the first day.
        Workout[] workouts = [Workout(At("2025-05-12 23:40"), minutes: 60, kilocalories: 600)];
        var samples = Samples(At("2025-05-12 23:00"), At("2025-05-13 02:00"));
        var nextDay = DayCalendar.RangeOf(new DateOnly(2025, 5, 13), Warsaw);

        var first = BurnedCalculator.Calculate(Day, RestingPerDay, samples, workouts)!;
        var second = BurnedCalculator.Calculate(nextDay, RestingPerDay, samples, workouts)!;

        Assert.Equal(200, first.Workouts[0].Kilocalories);
        Assert.Equal(400, second.Workouts[0].Kilocalories);
        Assert.Equal(40, first.DailyMovement); // 23:00-23:40
        Assert.Equal(80, second.DailyMovement); // 00:40-02:00
        Assert.Equal(4800 - 100, first.Resting + second.Resting);
    }

    [Fact]
    public void A_sample_across_midnight_is_shared_between_both_days()
    {
        ActivitySample[] samples = [new(At("2025-05-12 23:57"), 100, 0, null, null)];
        var nextDay = DayCalendar.RangeOf(new DateOnly(2025, 5, 13), Warsaw);

        Assert.Equal(30, BurnedCalculator.Calculate(Day, RestingPerDay, samples, [])!.DailyMovement);
        Assert.Equal(70, BurnedCalculator.Calculate(nextDay, RestingPerDay, samples, [])!.DailyMovement);
    }

    [Fact]
    public void Nothing_recorded_means_no_burned_energy_rather_than_resting_energy()
    {
        var otherDay = Samples(At("2025-05-10 08:00"), At("2025-05-10 10:00"));

        Assert.Null(BurnedCalculator.Calculate(Day, RestingPerDay, otherDay, []));
    }

    [Fact]
    public void The_total_is_always_the_sum_of_the_rounded_parts()
    {
        var burned = Calculate(
            Samples(At("2025-05-12 08:00"), At("2025-05-12 11:00"), kilocalories: 3.337),
            Workout(At("2025-05-12 08:07"), minutes: 33.3, kilocalories: 211.4, id: "a"),
            Workout(At("2025-05-12 09:11"), minutes: 12.7, kilocalories: 99.5, id: "b"));

        Assert.Equal(burned.Resting + burned.DailyMovement + burned.Workouts.Sum(w => w.Kilocalories), burned.Kilocalories);
    }

    private static Burned Calculate(IReadOnlyList<ActivitySample> samples, params Workout[] workouts)
        => BurnedCalculator.Calculate(Day, RestingPerDay, samples, workouts)!;
}
