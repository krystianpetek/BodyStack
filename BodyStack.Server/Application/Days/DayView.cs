using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Application.Days;

/// <summary>One day as the client sees it. All energy is in whole kcal, nutrients are in grams.</summary>
public sealed record DayView(
    DateOnly Date,
    DayState State,
    IReadOnlyList<MissingSide> Missing,
    DateTimeOffset? AsOf,
    EatenView? Eaten,
    BurnedView? Burned,
    SleepView? Sleep,
    IReadOnlyList<NightView> RecentNights,
    int? Balance)
{
    private const int RecentNightCount = 7;

    public static DayView From(Day day, WatchData? watch, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var sleepSessions = watch?.Sleep ?? [];
        var sleep = SleepTotals.For(day.Date, timeZone, sleepSessions);

        var recentNights = Enumerable.Range(0, RecentNightCount)
            .Select(i => day.Date.AddDays(i - RecentNightCount + 1))
            .Select(date => new NightView(date, SleepTotals.For(date, timeZone, sleepSessions) is { NightCount: > 0 } night
                ? night.NightSeconds
                : null))
            .ToList();

        return new DayView(
            day.Date,
            day.State,
            day.Missing,
            day.State == DayState.Current ? TimeZoneInfo.ConvertTime(now, timeZone) : null,
            day.Eaten is null ? null : EatenView.From(day.EatenKilocalories!.Value, day.Eaten, day.Meals),
            day.Burned is null ? null : BurnedView.From(day.Burned, timeZone),
            sleep is null ? null : new SleepView(sleep.Seconds, sleep.NightSeconds, sleep.NapSeconds),
            recentNights,
            day.Balance);
    }
}

public sealed record EatenView(
    int Kcal,
    decimal Protein,
    decimal Fat,
    decimal Carbohydrate,
    decimal Fiber,
    decimal Sugars,
    decimal Salt,
    IReadOnlyList<MealView> Meals)
{
    public static EatenView From(int kilocalories, Nutrients totals, IEnumerable<Meal> meals)
        => new(
            kilocalories,
            Grams(totals.Protein),
            Grams(totals.Fat),
            Grams(totals.Carbohydrate),
            Grams(totals.Fiber),
            Grams(totals.Sugars),
            Grams(totals.Salt),
            meals.Select(meal => new MealView(
                meal.Key,
                meal.Name,
                Kilocalories(meal.GetTotals().Energy),
                meal.Items.Select(item => new MealItemView(item.Name, Kilocalories(item.Nutrients.Energy))).ToList()))
                .ToList());

    private static decimal Grams(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    private static int Kilocalories(decimal value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}

public sealed record MealView(string Key, string Name, int Kcal, IReadOnlyList<MealItemView> Items);

public sealed record MealItemView(string Name, int Kcal);

public sealed record BurnedView(int Kcal, int Resting, int DailyMovement, IReadOnlyList<BurnedWorkoutView> Workouts)
{
    public static BurnedView From(Burned burned, TimeZoneInfo timeZone)
        => new(
            burned.Kilocalories,
            burned.Resting,
            burned.DailyMovement,
            burned.Workouts.Select(w => new BurnedWorkoutView(
                w.Workout.Id,
                w.Workout.Type,
                TimeZoneInfo.ConvertTime(w.Workout.Start, timeZone),
                (int)Math.Round(w.Workout.Duration.TotalSeconds),
                w.Kilocalories,
                w.Workout.DistanceMeters,
                w.Workout.AscentMeters,
                w.Workout.AverageHeartRate))
                .ToList());
}

/// <param name="Kcal">
/// The part of the workout's energy that belongs to this day. Zero when the watch recorded no calories, in which case
/// the energy is part of daily movement.
/// </param>
public sealed record BurnedWorkoutView(
    string Id,
    string Type,
    DateTimeOffset StartTime,
    int DurationSeconds,
    int Kcal,
    double? DistanceMeters,
    double? AscentMeters,
    double? AvgHeartRate);

public sealed record SleepView(int Seconds, int NightSeconds, int NapSeconds);

public sealed record NightView(DateOnly Date, int? Seconds);
