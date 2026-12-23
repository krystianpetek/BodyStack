using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Integrations.Demo;
using Xunit;
using Xunit.Abstractions;

namespace BodyStack.Server.Tests.Integrations.Demo;

/// <summary>What somebody who studies the demo's year has to find in it, and what they must not find.</summary>
public sealed class DemoRelationTests(ITestOutputHelper output)
{
    private static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public static TheoryData<string> Evenings =>
    [
        "2026-12-22 22:00:00 +01:00", "2027-03-01 22:00:00 +01:00", "2027-05-31 22:00:00 +02:00", "2027-10-31 22:00:00 +01:00",
        "2028-02-29 22:00:00 +01:00", "2029-08-15 22:00:00 +02:00",
    ];

    private sealed record Night(DateOnly Date, SleepSession Sleep, Day DayBefore, bool AfterLateWorkout);

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task A_large_deficit_lowers_hrv_a_little_the_next_night(string now)
    {
        var nights = (await ReadNightsAsync(now)).Where(n => n.DayBefore.Balance is not null).ToList();

        var (difference, margin, count) = Compare(nights, n => n.DayBefore.Balance < -500, n => n.Sleep.AverageHrv!.Value);

        Assert.InRange(count, 30, 110);
        Assert.InRange(difference, -10, -3);
        Assert.True(-difference > margin, $"{difference} ms, give or take {margin}");
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task A_late_workout_changes_nothing(string now)
    {
        var nights = await ReadNightsAsync(now);
        (string Name, Func<Night, double> Value)[] effects =
        [
            ("HRV", n => n.Sleep.AverageHrv!.Value),
            ("lowest heart rate", n => n.Sleep.LowestHeartRate!.Value),
            ("deep sleep", n => n.Sleep.Deep!.Value.TotalMinutes),
            ("length", n => n.Sleep.Duration.TotalMinutes),
        ];

        Assert.All(effects, effect =>
        {
            var (difference, margin, count) = Compare(nights, n => n.AfterLateWorkout, effect.Value);
            Assert.InRange(count, 25, 80);
            Assert.True(Math.Abs(difference) < margin, $"{effect.Name}: {difference}, give or take {margin}");
        });
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task A_nap_is_rare(string now)
    {
        var watch = await ReadWatchAsync(now);

        Assert.InRange(watch.Sleep.Count(s => s.IsNap), 4, 19);
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task The_watch_reports_about_6_percent_more_than_the_weight_says(string now)
    {
        var story = new DemoStory(Warsaw, new TestClock(now));
        var weights = story.GetWeights();
        var complete = (await DemoReader.ReadDaysAsync(now)).Where(day => day.State == DayState.Complete).ToList();

        // Over twelve weeks the weight follows a straight line. Over a year it comes back to where it was.
        var percents = complete.Chunk(12 * 7).Where(days => days.Length == 12 * 7).Select(days =>
        {
            var weighed = weights.Where(w => w.Key >= days[0].Date && w.Key <= days[^1].Date).ToDictionary();
            var body = days.Average(day => day.EatenKilocalories!.Value) - (KilogramsPerDay(weighed) * 7700);
            return ((days.Average(day => day.Burned!.Kilocalories) / body) - 1) * 100;
        }).ToList();
        output.WriteLine(string.Join(", ", percents));

        Assert.All(percents, percent => Assert.InRange(percent, 4, 8));
        Assert.InRange(percents.Average(), 5.3, 6.7);
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public void The_weight_is_there_on_most_days_and_believable(string now)
    {
        var story = new DemoStory(Warsaw, new TestClock(now));
        var weights = story.GetWeights();
        var days = story.Today.DayNumber - story.FirstDay.DayNumber + 1;

        Assert.InRange((double)weights.Count / days, 0.75, 0.95);
        Assert.All(weights.Values, kilograms => Assert.InRange(kilograms, 71.5m, 76.5m));
        Assert.All(weights.Zip(weights.Skip(1)), pair => Assert.InRange(Math.Abs(pair.Second.Value - pair.First.Value), 0, 1.9m));
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task Every_night_has_stages_that_fill_it_and_a_nap_has_none(string now)
    {
        var watch = await ReadWatchAsync(now);

        Assert.All(watch.Sleep.Where(s => !s.IsNap), night =>
        {
            Assert.Equal(night.Duration, night.Deep + night.Light + night.Rem + night.Awake);
            Assert.InRange(night.Deep!.Value / night.Duration, 0.1, 0.3);
            Assert.InRange(night.AverageHrv!.Value, 38, 82);
            Assert.InRange(night.LowestHeartRate!.Value, 41, 54);
            Assert.True(night.AverageHeartRate > night.LowestHeartRate);
        });
        Assert.All(watch.Sleep.Where(s => s.IsNap), nap =>
        {
            Assert.Null(nap.Deep);
            Assert.Null(nap.AverageHrv);
            Assert.Null(nap.LowestHeartRate);
        });
    }

    [Theory]
    [MemberData(nameof(Evenings))]
    public async Task Workouts_have_a_stress_score_a_temperature_and_a_place_on_the_clock(string now)
    {
        Assert.All((await ReadWatchAsync(now)).Workouts, workout =>
        {
            Assert.InRange(workout.TrainingStressScore!.Value, 10, 220);
            Assert.InRange(workout.AverageTemperature!.Value, -3, 30);
            Assert.Equal(Warsaw.GetUtcOffset(workout.Start), workout.UtcOffset);
        });
    }

    [Fact]
    public void One_mountain_half_marathon_is_always_about_five_weeks_away()
    {
        for (var date = new DateOnly(2027, 1, 1); date.Year < 2028; date = date.AddDays(1))
        {
            var race = new DemoStory(Warsaw, new TestClock($"{date:yyyy-MM-dd} 12:00:00 +00:00")).GetNextRace();

            Assert.Equal(DayOfWeek.Saturday, race.Date.DayOfWeek);
            Assert.InRange(race.Date.DayNumber - date.DayNumber, 32, 38);
            Assert.Equal(21.1, race.Kilometers);
        }
    }

    /// <summary>The difference of two averages, with the margin within which chance alone could make it (95%).</summary>
    private (double Difference, double Margin, int Count) Compare(
        IReadOnlyCollection<Night> nights, Func<Night, bool> isInGroup, Func<Night, double> value)
    {
        var groups = nights.ToLookup(isInGroup, value);
        var (group, others) = (groups[true].ToList(), groups[false].ToList());
        var difference = group.Average() - others.Average();
        var margin = 1.96 * Math.Sqrt((Variance(group) / group.Count) + (Variance(others) / others.Count));
        output.WriteLine($"{difference:0.00} ± {margin:0.00} ({group.Count} and {others.Count} nights)");
        return (difference, margin, group.Count);

        static double Variance(List<double> values)
        {
            var average = values.Average();
            return values.Average(v => (v - average) * (v - average));
        }
    }

    /// <summary>Slope of the straight line that fits the weights best.</summary>
    private static double KilogramsPerDay(IReadOnlyDictionary<DateOnly, decimal> weights)
    {
        var x = weights.Keys.Average(date => date.DayNumber);
        var y = weights.Values.Average(kilograms => (double)kilograms);
        return weights.Sum(w => (w.Key.DayNumber - x) * ((double)w.Value - y)) / weights.Sum(w => Math.Pow(w.Key.DayNumber - x, 2));
    }

    private static Task<WatchData> ReadWatchAsync(string now) => DemoReader.ReadWatchAsync(now);

    private static async Task<List<Night>> ReadNightsAsync(string now)
    {
        var watch = await ReadWatchAsync(now);
        var days = (await DemoReader.ReadDaysAsync(now)).ToDictionary(day => day.Date);
        var late = watch.Workouts
            .Where(w => TimeZoneInfo.ConvertTime(w.Time.End, Warsaw).TimeOfDay > TimeSpan.FromHours(19))
            .Select(w => DayCalendar.DateOf(w.Start, Warsaw))
            .ToHashSet();

        return watch.Sleep
            .Where(s => !s.IsNap)
            .Select(s => (Sleep: s, Date: DayCalendar.DateOf(s.End, Warsaw)))
            .Where(s => days.ContainsKey(s.Date.AddDays(-1)))
            .Select(s => new Night(s.Date, s.Sleep, days[s.Date.AddDays(-1)], late.Contains(s.Date.AddDays(-1))))
            .ToList();
    }
}
