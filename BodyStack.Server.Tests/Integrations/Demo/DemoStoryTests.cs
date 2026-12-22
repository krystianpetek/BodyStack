using System.Text.Json;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Integrations.Demo;
using BodyStack.Server.Integrations.Suunto;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BodyStack.Server.Tests.Integrations.Demo;

/// <summary>The demo's data, read through the real parsers and calculations.</summary>
public sealed class DemoStoryTests
{
    private static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public static TheoryData<string> Evenings =>
    [
        "2026-12-22 22:00:00 +01:00", "2027-03-01 22:00:00 +01:00", "2027-05-31 22:00:00 +02:00", "2027-10-31 22:00:00 +01:00",
        "2028-02-29 22:00:00 +01:00", "2029-08-15 22:00:00 +02:00",
    ];

    [Fact]
    public void The_story_always_covers_at_least_90_days_and_whole_months()
    {
        var clock = new TestClock("2026-01-01 12:00:00 +01:00");
        for (var date = new DateOnly(2026, 1, 1); date.Year < 2030; date = date.AddDays(1))
        {
            clock.SetTo($"{date:yyyy-MM-dd} 12:00:00 +00:00");
            var story = new DemoStory(Warsaw, clock);

            Assert.Equal(date, story.Today);
            Assert.Equal(1, story.FirstDay.Day);
            Assert.True(story.Today.DayNumber - story.FirstDay.DayNumber + 1 >= 90, $"Too short on {date}");
        }
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task Every_month_has_one_day_without_meals_and_one_without_watch_data(string now)
    {
        var days = await ReadAsync(now);
        var today = days[^1].Date;

        foreach (var month in days.GroupBy(day => (day.Date.Year, day.Date.Month)))
        {
            var incomplete = month.Where(day => day.State == DayState.Incomplete).ToList();
            var isYoung = month.Last().Date == today && today.Day < 11;
            if (!isYoung)
            {
                Assert.Single(incomplete, day => day.Missing is [MissingSide.Meals]);
                Assert.Single(incomplete, day => day.Missing is [MissingSide.Watch]);
                Assert.Equal(2, incomplete.Count);
            }
        }

        Assert.All(days.TakeLast(3), day => Assert.Empty(day.Missing));
    }

    [Fact]
    public void Gaps_stay_off_the_last_three_days_all_year_round()
    {
        for (var date = new DateOnly(2027, 1, 1); date.Year < 2028; date = date.AddDays(1))
        {
            var story = new DemoStory(Warsaw, new TestClock($"{date:yyyy-MM-dd} 21:30:00 +00:00"));
            var watched = story.GetSamples().Select(s => DayCalendar.DateOf(s.Start, Warsaw)).ToHashSet();
            for (var age = 0; age < 3; age++)
            {
                Assert.Contains(story.GetMeals(date.AddDays(-age)), meal => meal.Items.Count > 0);
                Assert.Contains(date.AddDays(-age), watched);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task The_balance_equals_its_parts_and_stays_believable(string now)
    {
        var days = await ReadAsync(now);

        foreach (var month in days.Where(day => day.State == DayState.Complete).GroupBy(day => day.Date.Month))
        {
            foreach (var day in month)
            {
                var burned = day.Burned!;
                Assert.Equal(day.EatenKilocalories - burned.Resting - burned.DailyMovement - burned.Workouts.Sum(w => w.Kilocalories), day.Balance);
                Assert.InRange(day.EatenKilocalories!.Value, 1900, 3800);
                Assert.InRange(burned.Kilocalories, 1950, 4300);
                Assert.InRange(day.Balance!.Value, -1100, 700);
            }

            Assert.InRange(month.Sum(day => day.Balance!.Value), -2500, 1500);
        }

        Assert.Contains(days, day => day.Balance > 100);
        Assert.Contains(days, day => day.Balance < -300);
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task Workouts_would_convince_a_runner(string now)
    {
        var watch = await ReadWatchAsync(now);

        Assert.Contains(watch.Workouts, w => w.Type == "gym");
        Assert.Contains(watch.Workouts, w => w.Type == "hiking");
        Assert.All(watch.Workouts, w =>
        {
            Assert.InRange(w.MaxHeartRate!.Value, w.AverageHeartRate!.Value + 5, 188);
            Assert.InRange(w.HeartRateZones.Sum(zone => zone.Seconds), w.Duration.TotalSeconds - 1, w.Duration.TotalSeconds + 1);

            // Suunto's samples hold a part of the workout's energy, never all of it.
            var inSamples = watch.Activity.Where(s => s.Time.Overlaps(w.Time)).Sum(s => s.Kilocalories);
            Assert.InRange(inSamples / w.Kilocalories!.Value, 0.4, 0.75);
        });

        var runs = watch.Workouts.Where(w => w.Type is "running" or "trail_running").ToList();
        Assert.All(runs, run =>
        {
            var kilometers = run.DistanceMeters!.Value / 1000;
            Assert.InRange(run.Duration.TotalMinutes / kilometers, 5.1, 8.2);
            Assert.InRange(run.AverageHeartRate!.Value, 134, 168);
            Assert.InRange(run.Kilocalories!.Value / kilometers, 70, 110);
            Assert.InRange(run.AscentMeters!.Value / kilometers, 2, 45);
        });

        var weekend = runs.Where(IsAtWeekend).Average(run => run.DistanceMeters!.Value);
        var weekday = runs.Where(run => !IsAtWeekend(run)).Average(run => run.DistanceMeters!.Value);
        Assert.True(weekend > weekday * 1.3, $"{weekend} m at weekends, {weekday} m in the week");

        static bool IsAtWeekend(Workout run) => run.Start.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task Nights_after_a_long_run_are_longer_and_hard_days_bring_more_food(string now)
    {
        var watch = await ReadWatchAsync(now);
        var days = await ReadAsync(now);
        var longRuns = watch.Workouts.Where(w => w.DistanceMeters > 11000 && w.Type == "trail_running")
            .Select(w => DayCalendar.DateOf(w.Start, Warsaw)).ToHashSet();

        var nights = watch.Sleep.Where(s => !s.IsNap).ToLookup(s => longRuns.Contains(DayCalendar.DateOf(s.End, Warsaw).AddDays(-1)), s => s.Duration.TotalHours);
        Assert.True(nights[true].Average() > nights[false].Average() + 0.5);
        Assert.All(nights.SelectMany(night => night), hours => Assert.InRange(hours, 5.5, 9.5));

        var eaten = days.Where(day => day.State == DayState.Complete).ToLookup(day => longRuns.Contains(day.Date), day => day.EatenKilocalories!.Value);
        Assert.True(eaten[true].Average() > eaten[false].Average() + 200);
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task Samples_would_convince_someone_who_counts_steps(string now)
    {
        var watch = await ReadWatchAsync(now);

        Assert.All(watch.Activity, sample =>
        {
            Assert.InRange(sample.Steps, 0, 1850);
            Assert.InRange(sample.HeartRate!.Value * 60, 45, 188);
            Assert.True(sample.Kilocalories >= 0);
        });

        // Nobody walks in their sleep.
        Assert.All(
            watch.Activity.Where(sample => watch.Sleep.Any(sleep => sleep.Start <= sample.Start && sample.Start < sleep.End)),
            sample => Assert.Equal(0, sample.Steps));
    }

    [Fact]
    public async Task Energy_agrees_with_the_macros_of_every_item()
    {
        var client = new DemoFitatuClient(new DemoStory(Warsaw, new TestClock("2026-12-22 22:00:00 +01:00")));
        for (var date = new DateOnly(2026, 9, 1); date <= new DateOnly(2026, 12, 22); date = date.AddDays(1))
        {
            foreach (var item in (await client.GetMealsAsync("", date, "", default)).SelectMany(meal => meal.Items))
            {
                var n = item.Nutrients;
                Assert.InRange((4 * n.Protein) + (9 * n.Fat) + (4 * n.Carbohydrate) + (2 * n.Fiber) - n.Energy, -2, 2);
                Assert.True(n.Sugars <= n.Carbohydrate, item.Name);
            }
        }
    }

    [Fact]
    public async Task Today_fills_up_during_the_day()
    {
        Assert.Equal(0, await MealsAt("00:00:30"));
        Assert.Equal(1, await MealsAt("09:00:00"));
        Assert.Equal(3, await MealsAt("15:00:00"));
        Assert.Equal(5, await MealsAt("22:00:00"));

        // The run of that Tuesday appears once it is over.
        Assert.DoesNotContain((await ReadWatchAsync("2026-12-22 16:00:00 +01:00")).Workouts, IsToday);
        Assert.Contains((await ReadWatchAsync("2026-12-22 22:00:00 +01:00")).Workouts, IsToday);
        Assert.All((await ReadWatchAsync("2026-12-22 16:00:00 +01:00")).Activity, s => Assert.True(s.Start.UtcDateTime <= new DateTime(2026, 12, 22, 15, 0, 1)));

        static bool IsToday(Workout workout) => DayCalendar.DateOf(workout.Start, Warsaw) == new DateOnly(2026, 12, 22);
        static async Task<int> MealsAt(string time) => (await ReadAsync($"2026-12-22 {time} +01:00"))[^1].Meals.Count;
    }

    [Theory]
    [InlineData("2027-03-28", 23)]
    [InlineData("2027-10-31", 25)]
    [InlineData("2027-01-01", 24)]
    public async Task Days_on_which_the_clocks_change_are_covered_from_start_to_end(string date, int hours)
    {
        var watch = await ReadWatchAsync($"{DateOnly.Parse(date).AddDays(1):yyyy-MM-dd} 12:00:00 +00:00");
        var range = DayCalendar.RangeOf(DateOnly.Parse(date), Warsaw);

        var samples = watch.Activity.Where(s => s.Start >= range.Start && s.Start < range.End).ToList();

        Assert.Equal(hours * 6, samples.Count);
        Assert.Equal(range.Start, samples[0].Start);
        Assert.Equal(range.End, samples[^1].Time.End);
    }

    [Fact]
    public async Task A_day_looks_the_same_whenever_it_is_looked_at()
    {
        var early = await ReadAsync("2026-11-20 23:59:00 +01:00");
        var late = await ReadAsync("2027-02-10 08:00:00 +01:00");

        var both = late.Where(day => day.Date < new DateOnly(2026, 11, 20)).ToList();
        Assert.Equal(19, both.Count);
        foreach (var day in both)
        {
            Assert.Equal(JsonSerializer.Serialize(early.Single(d => d.Date == day.Date)), JsonSerializer.Serialize(day));
        }
    }

    private static async Task<WatchData> ReadWatchAsync(string now)
    {
        var client = new DemoSuuntoClient(new DemoStory(Warsaw, new TestClock(now)), new SuuntoParser(NullLogger<SuuntoParser>.Instance));
        return new WatchData(
            await client.GetActivityAsync("", default),
            await client.GetWorkoutsAsync("", default),
            await client.GetSleepAsync("", default),
            await client.GetProfileAsync("", default));
    }

    private static async Task<List<Day>> ReadAsync(string now)
    {
        var clock = new TestClock(now);
        var story = new DemoStory(Warsaw, clock);
        var client = new DemoFitatuClient(story);
        var watch = await ReadWatchAsync(now);

        var days = new List<Day>();
        for (var date = story.FirstDay; date <= story.Today; date = date.AddDays(1))
        {
            IReadOnlyList<Meal> meals = await client.GetMealsAsync("", date, "", default);
            days.Add(Day.Create(date, story.Now, Warsaw, meals, mealsPending: false, watch));
        }

        return days;
    }
}
