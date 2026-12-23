using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Tests.Integrations.Demo;
using Xunit;
using static BodyStack.Server.Tests.Domain.WatchDataBuilder;

namespace BodyStack.Server.Tests.Domain.Days;

/// <summary>
/// The screen "Where does this number come from" shows the steps in the answer. Here they always lead to the number that
/// the day shows.
/// </summary>
public sealed class ExplanationTests
{
    private static readonly DateOnly Date = new(2025, 5, 12);

    // Energy with decimals, so that rounding every part on its own would miss the total.
    private static readonly IReadOnlyList<Meal> Meals =
    [
        new("breakfast", "Breakfast", [Item("Porridge", 400.4m), Item("Coffee", 5.4m), Item("Banana", 104.4m)]),
        new("lunch", "Lunch", []),
        new("dinner", "Dinner", [Item("Pasta", 700.4m), Item("Sauce", 210.4m)]),
    ];

    private static readonly WatchData Everything = Watch(
        Samples(At("2025-05-12 06:30"), At("2025-05-13 02:00"), kilocalories: 7.77),
        [
            Workout(At("2025-05-12 08:07"), minutes: 61.3, kilocalories: 611.4, id: "morning"),
            Workout(At("2025-05-12 18:03"), minutes: 45, kilocalories: null, id: "without calories"),
            Workout(At("2025-05-12 23:31"), minutes: 77.7, kilocalories: 733.3, id: "over midnight"),
        ],
        [
            new(At("2025-05-11 23:10"), TimeSpan.FromSeconds(26111), IsNap: false)
            {
                Deep = TimeSpan.FromSeconds(5111), Light = TimeSpan.FromSeconds(13777), Rem = TimeSpan.FromSeconds(5555), Awake = TimeSpan.FromSeconds(1668),
            },
            new(At("2025-05-12 14:00"), TimeSpan.FromSeconds(1499), IsNap: true),
        ]);

    [Fact]
    public void An_ordinary_day_adds_up()
    {
        var day = View(Date, "2025-05-20 12:00", Meals, Everything);

        AssertAddsUp(day);
        Assert.Equal(1421, day.Eaten!.Kcal);
        Assert.Equal(day.Eaten.Kcal - day.Burned!.Kcal, day.Balance);
        Assert.Equal(3, day.Burned.Workouts.Count);
        Assert.True(day.Burned.Overlap > 0);
    }

    [Fact]
    public void An_incomplete_day_adds_up_on_the_side_it_has()
    {
        var withoutMeals = View(Date, "2025-05-20 12:00", [], Everything);
        AssertAddsUp(withoutMeals);
        Assert.Null(withoutMeals.Eaten);
        Assert.NotNull(withoutMeals.Burned);
        Assert.Null(withoutMeals.Balance);

        var withoutWatch = View(Date, "2025-05-20 12:00", Meals, null);
        AssertAddsUp(withoutWatch);
        Assert.NotNull(withoutWatch.Eaten);
        Assert.Null(withoutWatch.Burned);
        Assert.Null(withoutWatch.Balance);
    }

    [Theory]
    [InlineData("2025-05-12 00:05")]
    [InlineData("2025-05-12 08:33")] // during the first workout
    [InlineData("2025-05-12 15:47")]
    [InlineData("2025-05-12 23:59")]
    public void The_current_day_adds_up_at_any_time(string now)
    {
        var day = View(Date, now, Meals, Everything with { Activity = Samples(At("2025-05-12 00:00"), At(now), kilocalories: 7.77) });

        AssertAddsUp(day);
        Assert.Equal(DayState.Current, day.State);
        Assert.Equal(At(now), day.Burned!.To);
    }

    [Fact]
    public void A_workout_over_midnight_adds_up_on_both_days_and_says_how_much_is_elsewhere()
    {
        var first = View(Date, "2025-05-20 12:00", Meals, Everything);
        var second = View(Date.AddDays(1), "2025-05-20 12:00", Meals, Everything);

        AssertAddsUp(first);
        AssertAddsUp(second);
        var (before, after) = (first.Burned!.Workouts[^1], Assert.Single(second.Burned!.Workouts));
        Assert.Equal((733, 733), (before.WholeKcal!.Value, after.WholeKcal!.Value));
        Assert.InRange(before.Kcal + after.Kcal, 732, 734); // rounded on each day
        Assert.True(before.Kcal > 0 && after.Kcal > 0);
    }

    [Fact]
    public void Workouts_at_the_same_time_add_up()
    {
        var watch = Watch(
            Samples(At("2025-05-12 08:00"), At("2025-05-12 12:00"), kilocalories: 3.337),
            [
                Workout(At("2025-05-12 08:07"), minutes: 33.3, kilocalories: 211.4, id: "a"),
                Workout(At("2025-05-12 08:21"), minutes: 52.7, kilocalories: 599.5, id: "b"),
            ]);

        AssertAddsUp(View(Date, "2025-05-20 12:00", Meals, watch));
    }

    [Theory]
    [InlineData("2025-03-30")]
    [InlineData("2025-10-26")]
    public void A_day_on_which_the_clocks_change_adds_up(string date)
    {
        var watch = Watch(
            Samples(At($"{date} 00:00"), At($"{date} 23:50"), kilocalories: 7.77),
            [Workout(At($"{date} 01:30"), minutes: 100, kilocalories: 777.7)]);

        AssertAddsUp(View(DateOnly.Parse(date), "2025-12-01 12:00", Meals, watch));
    }

    [Fact]
    public void Stages_that_cannot_be_right_are_not_shown_and_the_night_still_adds_up()
    {
        var night = new SleepSession(At("2025-05-11 23:10"), TimeSpan.FromHours(7), IsNap: false);
        SleepSession[] nights =
        [
            night,
            night with { Deep = TimeSpan.FromHours(4), Light = TimeSpan.FromHours(4), Rem = TimeSpan.FromHours(4) },
            night with { Deep = TimeSpan.FromHours(2) },
            night with { Deep = TimeSpan.FromHours(2), Light = TimeSpan.FromHours(3), Rem = TimeSpan.FromHours(2), Awake = TimeSpan.FromHours(1) },
        ];

        var views = nights.Select(n => View(Date, "2025-05-20 12:00", Meals, Watch(sleep: [n]))).ToList();

        Assert.All(views, AssertAddsUp);
        Assert.Equal([new SleepPart(SleepPartKind.Unknown, 420)], views[0].Sleep!.Parts);
        Assert.Equal([new SleepPart(SleepPartKind.Unknown, 420)], views[1].Sleep!.Parts);
        Assert.Equal([new SleepPart(SleepPartKind.Deep, 120), new SleepPart(SleepPartKind.Unknown, 300)], views[2].Sleep!.Parts);
        Assert.Equal(60, views[3].Sleep!.AwakeOutsideMinutes);
    }

    [Fact]
    public async Task Every_day_of_the_demo_adds_up()
    {
        const string now = "2027-10-31 18:20:00 +01:00";
        var watch = await DemoReader.ReadWatchAsync(now);
        var days = await DemoReader.ReadDaysAsync(now);

        Assert.True(days.Count > 365);
        Assert.All(days, day => AssertAddsUp(DayView.From(new(day, watch, watch.Sleep, UpdatesView.From()), DateTimeOffset.Parse(now), Warsaw)));
    }

    private static void AssertAddsUp(DayView day)
    {
        if (day.Eaten is { } eaten)
        {
            Assert.Equal(eaten.Kcal, eaten.Meals.Sum(meal => meal.Kcal));
            Assert.All(eaten.Meals, meal => Assert.Equal(meal.Kcal, meal.Items.Sum(item => item.Kcal)));
        }

        if (day.Burned is { } burned)
        {
            // Samples, workouts, overlap, result: the four steps in the order of the screen.
            Assert.Equal(burned.CountedTwice, burned.InSamples + burned.InWorkouts);
            Assert.Equal(burned.DailyMovement, burned.InSamples - burned.Overlap);
            Assert.Equal(burned.InWorkouts, burned.Workouts.Sum(workout => workout.Kcal));
            Assert.Equal(burned.Kcal, burned.CountedTwice - burned.Overlap + burned.Resting);
            Assert.Equal(burned.Kcal, burned.DailyMovement + burned.InWorkouts + burned.Resting);

            // The bars of the chart are rounded to 0.1 kcal each.
            var tolerance = 0.51 + (burned.Samples.Count * 0.05);
            Assert.InRange(burned.Samples.Sum(s => s.Kcal), burned.InSamples - tolerance, burned.InSamples + tolerance);
            Assert.InRange(burned.Samples.Sum(s => s.DuringWorkouts), burned.Overlap - tolerance - 1, burned.Overlap + tolerance + 1);
            Assert.InRange(burned.RestingPerDay * burned.RestingSeconds / 86400.0, burned.Resting - 1.1, burned.Resting + 1.1);
        }

        if (day.Sleep is { } sleep)
        {
            Assert.Equal(sleep.Minutes, sleep.Parts.Sum(part => part.Minutes));
            Assert.Equal(sleep.Seconds, sleep.NightSeconds + sleep.NapSeconds);
            Assert.InRange((sleep.Minutes * 60) - sleep.Seconds, -30, 30);
        }

        Assert.Equal(day.State == DayState.Complete ? day.Eaten!.Kcal - day.Burned!.Kcal : null, day.Balance);
    }

    private static MealItem Item(string name, decimal energy) => new(name, new(energy, 1, 1, 1, 1, 1, 1));

    private static DayView View(DateOnly date, string now, IReadOnlyList<Meal> meals, WatchData? watch)
        => DayView.From(
            new(Day.Create(date, At(now), Warsaw, meals, mealsPending: false, watch), watch, watch?.Sleep ?? [], UpdatesView.From()),
            At(now),
            Warsaw);
}
