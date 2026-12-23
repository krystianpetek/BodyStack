using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Integrations.Demo;

/// <param name="Kilometers">Length of the route.</param>
internal sealed record DemoRace(DemoName Name, DateOnly Date, double Kilometers, double AscentMeters);

/// <summary>What the made-up person has entered and measured up to now.</summary>
/// <remarks>The story covers the current month and the twelve before it.</remarks>
internal sealed class DemoStory(TimeZoneInfo timeZone, TimeProvider clock)
{
    private const int EarlierMonths = 12;

    private static readonly TimeOnly WeighingTime = new(7, 0);

    public TimeZoneInfo TimeZone { get; } = timeZone;

    public DateTimeOffset Now { get; } = clock.GetUtcNow();

    public DateOnly Today => DayCalendar.DateOf(Now, TimeZone);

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

        var day = new DemoDay(date, TimeZone);
        var nothingEntered = DemoGaps.WithoutMeals(date) && IsGapShown(date);
        return day.GetMeals()
            .Select(meal => nothingEntered || day.At(meal.Time) > Now ? meal with { Items = [] } : meal)
            .ToList();
    }

    /// <summary>The next moment at which meals or weights change, at the latest midnight.</summary>
    public DateTimeOffset GetNextChange()
    {
        var today = new DemoDay(Today, TimeZone);
        return today.GetMeals()
            .Select(meal => today.At(meal.Time))
            .Append(today.At(WeighingTime))
            .Append(DayCalendar.RangeOf(Today, TimeZone).End)
            .Where(time => time > Now)
            .Min();
    }

    /// <summary>What the scale showed, on the mornings somebody stepped on it.</summary>
    public IReadOnlyDictionary<DateOnly, decimal> GetWeights()
    {
        var weights = new Dictionary<DateOnly, decimal>();
        for (var date = FirstDay; date <= Today; date = date.AddDays(1))
        {
            if (DemoPerson.ScaleOn(date) is { } kilograms && new DemoDay(date, TimeZone).At(WeighingTime) <= Now)
            {
                weights[date] = kilograms;
            }
        }

        return weights;
    }

    /// <summary>The race the person trains for. It is always about five weeks away, on a Saturday.</summary>
    public DemoRace GetNextRace()
    {
        var date = Today.AddDays(32);
        return new DemoRace(
            new("Półmaraton górski", "Mountain half marathon"),
            date.AddDays(((int)DayOfWeek.Saturday - (int)date.DayOfWeek + 7) % 7),
            Kilometers: 21.1,
            AscentMeters: 890);
    }

    /// <summary>Samples up to now. The one that is being measured is already there, so today is never without watch data.</summary>
    public IEnumerable<DemoSample> GetSamples(DateOnly from, DateOnly to)
        => WatchDays(from, to).SelectMany(day => day.GetSamples()).Where(sample => sample.Start <= Now);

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

    private IEnumerable<DemoDay> WatchDays() => WatchDays(FirstDay, Today);

    private IEnumerable<DemoDay> WatchDays(DateOnly from, DateOnly to)
    {
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            if (!DemoGaps.WithoutWatch(date) || !IsGapShown(date))
            {
                yield return new DemoDay(date, TimeZone);
            }
        }
    }

    private bool IsGapShown(DateOnly date) => Today.DayNumber - date.DayNumber >= DemoGaps.ShownAfterDays;
}
