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
    IReadOnlyList<Meal> Meals,
    Nutrients? Eaten,
    Burned? Burned,
    bool MealsPending)
{
    public int? EatenKilocalories => Eaten is null ? null : (int)Math.Round(Eaten.Energy, MidpointRounding.AwayFromZero);

    /// <summary>Sides without data. A future day misses nothing yet, and pending meals are not known to be missing.</summary>
    public IReadOnlyList<MissingSide> Missing { get; } = FindMissing(State, Eaten, Burned, MealsPending);

    /// <summary>Eaten minus burned. Only complete days have one.</summary>
    public int? Balance => State == DayState.Complete ? EatenKilocalories - Burned?.Kilocalories : null;

    /// <param name="meals">Null when the meals were never fetched.</param>
    /// <param name="mealsPending">The meals were never fetched, but there is a connection to fetch them from.</param>
    /// <param name="watch">Null when there is no usable connection to the watch data.</param>
    public static Day Create(
        DateOnly date,
        DateTimeOffset now,
        TimeZoneInfo timeZone,
        IReadOnlyList<Meal>? meals,
        bool mealsPending,
        WatchData? watch)
    {
        var today = DayCalendar.DateOf(now, timeZone);
        var entered = (meals ?? []).Where(meal => meal.Items.Count > 0).ToList();
        var eaten = entered.Count > 0 ? Nutrients.Sum(entered.Select(meal => meal.GetTotals())) : null;
        var burned = date > today || watch is null ? null : CalculateBurned(date, now, timeZone, watch);

        var state = date > today ? DayState.Future
            : date == today ? DayState.Current
            : eaten is null || burned is null ? DayState.Incomplete
            : DayState.Complete;

        return new Day(date, state, entered, eaten, burned, mealsPending && state != DayState.Future);
    }

    private static Burned? CalculateBurned(DateOnly date, DateTimeOffset now, TimeZoneInfo timeZone, WatchData watch)
    {
        var day = DayCalendar.RangeOf(date, timeZone);
        var passed = day with { End = now < day.End ? now : day.End };

        var profile = watch.Profile;
        var restingPerDay = BmrCalculator.CalculateBmr(profile.WeightKg, profile.HeightCm, profile.GetAge(date), profile.Gender);

        return BurnedCalculator.Calculate(passed, restingPerDay, watch.Activity, watch.Workouts);
    }

    private static List<MissingSide> FindMissing(DayState state, Nutrients? eaten, Burned? burned, bool mealsPending)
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

        if (burned is null)
        {
            missing.Add(MissingSide.Watch);
        }

        return missing;
    }
}
