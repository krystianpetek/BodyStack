using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Integrations.Demo;

/// <summary>What the made-up person has entered and measured up to now.</summary>
/// <remarks>The story covers the current month and the three before it, which is always at least 90 days.</remarks>
internal sealed class DemoStory(TimeZoneInfo timeZone, TimeProvider clock)
{
    private const int EarlierMonths = 3;

    public DateTimeOffset Now { get; } = clock.GetUtcNow();

    public DateOnly Today => DayCalendar.DateOf(Now, timeZone);

    public DateOnly FirstDay => new DateOnly(Today.Year, Today.Month, 1).AddMonths(-EarlierMonths);

    /// <summary>Whether both dates are in the months of the story, including the rest of the current one.</summary>
    public bool Covers(DateOnly from, DateOnly to)
        => from >= FirstDay && to <= new YearMonth(Today.Year, Today.Month).LastDay;

    /// <returns>All meals of the date. Meals that are still to come have no items, and neither has a day on which nothing was entered.</returns>
    public IReadOnlyList<DemoMeal> GetMeals(DateOnly date)
    {
        if (date < FirstDay || date > Today)
        {
            return [];
        }

        var day = new DemoDay(date, timeZone);
        var nothingEntered = DemoGaps.WithoutMeals(date) && IsGapShown(date);
        return day.GetMeals()
            .Select(meal => nothingEntered || day.At(meal.Time) > Now ? meal with { Items = [] } : meal)
            .ToList();
    }

    /// <summary>The next moment at which meals change: the next meal, or midnight.</summary>
    public DateTimeOffset GetNextMealChange()
    {
        var today = new DemoDay(Today, timeZone);
        return today.GetMeals()
            .Select(meal => today.At(meal.Time))
            .Append(DayCalendar.RangeOf(Today, timeZone).End)
            .Where(time => time > Now)
            .Min();
    }

    /// <summary>Samples up to now. The one that is being measured is already there, so today is never without watch data.</summary>
    public IEnumerable<DemoSample> GetSamples()
        => WatchDays().SelectMany(day => day.GetSamples()).Where(sample => sample.Start <= Now);

    public IEnumerable<(DemoWorkout Workout, DateTimeOffset Start)> GetWorkouts()
    {
        foreach (var day in WatchDays())
        {
            if (day.Workout is { } workout && day.At(workout.Start) is var start && start + workout.Duration <= Now)
            {
                yield return (workout, start);
            }
        }
    }

    public IEnumerable<DemoSleep> GetSleep()
        => from day in WatchDays()
           from sleep in new[] { day.GetNight(), day.GetNap() }
           where sleep is not null && sleep.End <= Now
           select sleep;

    /// <summary>When the watch data changes next.</summary>
    public static DateTimeOffset NextSampleAfter(DateTimeOffset moment)
        => new(moment.UtcTicks - (moment.UtcTicks % ActivitySample.Length.Ticks) + ActivitySample.Length.Ticks, TimeSpan.Zero);

    private IEnumerable<DemoDay> WatchDays()
    {
        for (var date = FirstDay; date <= Today; date = date.AddDays(1))
        {
            if (!DemoGaps.WithoutWatch(date) || !IsGapShown(date))
            {
                yield return new DemoDay(date, timeZone);
            }
        }
    }

    private bool IsGapShown(DateOnly date) => Today.DayNumber - date.DayNumber >= DemoGaps.ShownAfterDays;
}
