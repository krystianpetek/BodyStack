using BodyStack.Server.Application.Days;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Domain.Watch;
using Xunit;
using static BodyStack.Server.Tests.Domain.WatchDataBuilder;

namespace BodyStack.Server.Tests.Domain.Days;

public sealed class DayTests
{
    private static readonly DateOnly Date = new(2025, 5, 12);
    private static readonly DateTimeOffset Later = At("2025-05-20 12:00");

    private static readonly IReadOnlyList<Meal> Meals =
    [
        new("breakfast", "Breakfast", [new("Porridge", new(400, 15, 8, 60, 6, 10, 0.2m)), new("Coffee", new(5.4m, 0, 0, 1, 0, 0, 0))]),
        new("lunch", "Lunch", []),
        new("dinner", "Dinner", [new("Pasta", new(1500, 50, 40, 200, 12, 14, 3))]),
    ];

    [Fact]
    public void A_past_day_with_both_sides_is_complete_and_has_a_balance()
    {
        var day = Create(Meals, Watch(Samples(At("2025-05-12 08:00"), At("2025-05-12 10:00"))));

        Assert.Equal(DayState.Complete, day.State);
        Assert.Equal(1905, day.EatenKilocalories);
        Assert.Equal(1905 - 2520, day.Balance);
        Assert.Empty(day.Missing);
        Assert.Equal(["breakfast", "dinner"], day.Eaten!.Meals.Select(m => m.Key));
    }

    [Fact]
    public void A_past_day_without_meals_says_so_and_has_no_balance()
    {
        var day = Create([new Meal("lunch", "Lunch", [])], Watch(Samples(At("2025-05-12 08:00"), At("2025-05-12 10:00"))));

        Assert.Equal(DayState.Incomplete, day.State);
        Assert.Equal([MissingSide.Meals], day.Missing);
        Assert.Null(day.Balance);
        Assert.Equal(2520, day.Burned!.Kilocalories);
    }

    [Fact]
    public void A_past_day_without_watch_data_says_so_and_has_no_balance()
    {
        var day = Create(Meals, Watch());

        Assert.Equal(DayState.Incomplete, day.State);
        Assert.Equal([MissingSide.Watch], day.Missing);
        Assert.Null(day.Burned);
        Assert.Null(day.Balance);
    }

    [Fact]
    public void Meals_that_were_never_fetched_are_pending_rather_than_missing()
    {
        var watch = Watch(Samples(At("2025-05-12 08:00"), At("2025-05-12 10:00")));

        var day = Day.Create(Date, Later, Warsaw, meals: null, mealsPending: true, watch);

        Assert.True(day.MealsPending);
        Assert.Empty(day.Missing);
        Assert.Equal(DayState.Incomplete, day.State);
        Assert.Null(day.Balance);
    }

    [Fact]
    public void The_current_day_counts_resting_energy_only_until_now_and_has_no_balance()
    {
        var now = At("2025-05-12 18:00");
        var watch = Watch(Samples(At("2025-05-12 08:00"), At("2025-05-12 10:00")));

        var day = Day.Create(Date, now, Warsaw, Meals, mealsPending: false, watch);

        Assert.Equal(DayState.Current, day.State);
        Assert.Equal(1800, day.Burned!.Resting);
        Assert.Equal(120, day.Burned.DailyMovement);
        Assert.Null(day.Balance);
    }

    [Fact]
    public void Today_is_decided_in_the_persons_time_zone()
    {
        // 22:30 UTC on the 11th is already the 12th in Warsaw.
        var now = new DateTimeOffset(2025, 5, 11, 22, 30, 0, TimeSpan.Zero);

        Assert.Equal(DayState.Current, Day.Create(Date, now, Warsaw, null, false, null).State);
    }

    [Fact]
    public void A_future_day_shows_planned_meals_but_misses_nothing_and_has_no_balance()
    {
        var day = Day.Create(Date, At("2025-05-11 12:00"), Warsaw, Meals, mealsPending: false, Watch());

        Assert.Equal(DayState.Future, day.State);
        Assert.Equal(1905, day.EatenKilocalories);
        Assert.Empty(day.Missing);
        Assert.Null(day.Burned);
        Assert.Null(day.Balance);
    }

    [Theory]
    [InlineData("2025-03-30", 2300)]
    [InlineData("2025-10-26", 2500)]
    public void When_the_clocks_change_resting_energy_follows_the_real_length_of_the_day(string date, int resting)
    {
        var watch = Watch(Samples(At($"{date} 12:00"), At($"{date} 13:00")));

        var day = Day.Create(DateOnly.Parse(date), At("2025-12-01 12:00"), Warsaw, Meals, false, watch);

        Assert.Equal(resting, day.Burned!.Resting);
        Assert.Equal(60, day.Burned.DailyMovement);
    }

    [Fact]
    public void A_nights_sleep_belongs_to_the_day_of_waking_up()
    {
        SleepSession[] sleep =
        [
            new(At("2025-05-11 23:00"), TimeSpan.FromHours(7), IsNap: false),
            new(At("2025-05-12 14:00"), TimeSpan.FromMinutes(30), IsNap: true),
            new(At("2025-05-12 22:30"), TimeSpan.FromHours(8), IsNap: false),
        ];

        Assert.Null(SleepTotals.For(new(2025, 5, 11), Warsaw, sleep));

        var totals = SleepTotals.For(Date, Warsaw, sleep)!;
        Assert.Equal(7 * 3600, totals.NightSeconds);
        Assert.Equal(1800, totals.NapSeconds);
        Assert.Equal(8 * 3600, SleepTotals.For(new(2025, 5, 13), Warsaw, sleep)!.Seconds);
    }

    [Fact]
    public void The_day_view_lists_the_last_seven_nights_oldest_first()
    {
        SleepSession[] sleep = [new(At("2025-05-11 23:00"), TimeSpan.FromHours(7), IsNap: false)];
        var watch = Watch(sleep: sleep);

        var view = DayView.From(Create(Meals, watch), watch, Later, Warsaw);

        Assert.Equal(7, view.RecentNights.Count);
        Assert.Equal(new NightView(new(2025, 5, 6), null), view.RecentNights[0]);
        Assert.Equal(new NightView(Date, 7 * 3600), view.RecentNights[6]);
    }

    [Fact]
    public void The_month_averages_only_complete_days_and_keeps_a_running_balance()
    {
        var samples = Samples(At("2025-05-01 08:00"), At("2025-05-01 10:00"))
            .Concat(Samples(At("2025-05-02 08:00"), At("2025-05-02 10:00")))
            .Concat(Samples(At("2025-05-04 08:00"), At("2025-05-04 10:00")))
            .ToList();
        var watch = Watch(samples);
        var now = At("2025-05-04 12:00");
        Day[] days =
        [
            Day.Create(new(2025, 5, 1), now, Warsaw, Meals, false, watch),
            Day.Create(new(2025, 5, 2), now, Warsaw, [], false, watch), // no meals
            Day.Create(new(2025, 5, 3), now, Warsaw, Meals, false, watch), // no watch data
            Day.Create(new(2025, 5, 4), now, Warsaw, Meals, false, watch), // current
        ];

        var month = MonthView.From(new YearMonth(2025, 5), days);

        Assert.Equal(new MonthAveragesView(1, 1905, 2520, -615), month.Averages);
        Assert.Equal([-615, -615, -615, -615], month.Days.Select(d => d.RunningBalance));
        Assert.Equal([-615, null, null, null], month.Days.Select(d => d.Balance));
    }

    [Fact]
    public void A_month_without_complete_days_has_no_averages()
    {
        Assert.Null(MonthView.From(new YearMonth(2025, 5), [Create(Meals, null)]).Averages);
    }

    private static Day Create(IReadOnlyList<Meal> meals, WatchData? watch)
        => Day.Create(Date, Later, Warsaw, meals, mealsPending: false, watch);
}
