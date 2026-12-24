using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Domain.Services;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Days;

public enum DayState
{
    Complete,
    Incomplete,
    Current,
    Future,
}

public enum MissingSide
{
    Meals,
    Watch,
}

/// <summary>One calendar date of one person: what they ate, what they burned and how the two compare.</summary>
public sealed record Day(
    DateOnly Date,
    DayState State,
    Eaten? Eaten,
    Burned? Burned,
    bool MealsPending,
    bool WatchPending)
{
    public bool IsPending => MealsPending || WatchPending;

    public int? EatenKilocalories => Eaten?.Kilocalories;

    /// <summary>Sides without data. A future day misses nothing yet, and a pending side is not known to be missing.</summary>
    public IReadOnlyList<MissingSide> Missing { get; } = FindMissing(State, Eaten, Burned, MealsPending, WatchPending);

    /// <summary>Eaten minus burned. Only complete days have one.</summary>
    public int? Balance => State == DayState.Complete ? EatenKilocalories - Burned?.Kilocalories : null;

    /// <param name="meals">Null when the meals were never fetched.</param>
    /// <param name="mealsPending">
    /// The meals were never fetched, but there is a connection to fetch them from. Or there are some, but more may have
    /// been entered before the day ended.
    /// </param>
    /// <param name="watch">Null when there is no usable connection to the watch data, or none has come yet.</param>
    /// <param name="watchPending">Newer watch data may come, so a day without any is not known to have none.</param>
    /// <param name="standIn">
    /// The total from intervals.icu, for a day about which Fitatu cannot say anything. Meals always win over it.
    /// </param>
    public static Day Create(
        DateOnly date,
        DateTimeOffset now,
        TimeZoneInfo timeZone,
        IReadOnlyList<Meal>? meals,
        bool mealsPending,
        WatchData? watch,
        bool watchPending = false,
        EatenTotal? standIn = null)
    {
        var today = DayCalendar.DateOf(now, timeZone);
        var eaten = EatenCalculator.Calculate(meals ?? []) ?? (standIn is null ? null : Eaten.FromTotal(standIn));
        var burned = date > today || watch is null ? null : CalculateBurned(date, now, timeZone, watch);

        var isWatchPending = burned is null && (watchPending || (watch is { IsLast: false } && !IsKnown(date, now, timeZone, watch)));

        var state = date > today ? DayState.Future
            : date == today ? DayState.Current
            : eaten is null || burned is null || mealsPending ? DayState.Incomplete
            : DayState.Complete;

        return new Day(
            date, state, eaten, burned, mealsPending && state != DayState.Future, isWatchPending && state != DayState.Future);
    }

    private static Burned? CalculateBurned(DateOnly date, DateTimeOffset now, TimeZoneInfo timeZone, WatchData watch)
    {
        var day = DayCalendar.RangeOf(date, timeZone);
        var passed = day with { End = now < day.End ? now : day.End };
        if (watch.KnownUntil is { } known && known < passed.End)
        {
            // The rest of a past day would count as rest, which makes a wrong number and not an early one.
            if (now >= day.End || known <= day.Start)
            {
                return null;
            }

            passed = passed with { End = known };
        }

        var profile = watch.Profile;
        var restingPerDay = BmrCalculator.CalculateBmr(profile.WeightKg, profile.HeightCm, profile.GetAge(date), profile.Gender);

        return BurnedCalculator.Calculate(passed, restingPerDay, watch.ActivityDuring(passed), watch.Workouts);
    }

    /// <summary>Whether the watch data reaches the end of the day, or the present moment.</summary>
    private static bool IsKnown(DateOnly date, DateTimeOffset now, TimeZoneInfo timeZone, WatchData watch)
    {
        var end = DayCalendar.RangeOf(date, timeZone).End;
        return watch.KnownUntil is not { } known || known >= (now < end ? now : end);
    }

    private static List<MissingSide> FindMissing(
        DayState state, Eaten? eaten, Burned? burned, bool mealsPending, bool watchPending)
    {
        var missing = new List<MissingSide>();
        if (state == DayState.Future)
        {
            return missing;
        }

        if (eaten is null && !mealsPending)
        {
            missing.Add(MissingSide.Meals);
        }

        if (burned is null && !watchPending)
        {
            missing.Add(MissingSide.Watch);
        }

        return missing;
    }
}
