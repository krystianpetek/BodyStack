using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Days;

namespace BodyStack.Server.Application.Days;

/// <summary>One day as the client sees it. All energy is in whole kcal, nutrients are in grams.</summary>
/// <remarks>
/// A past day whose meals or watch data are not known yet is incomplete, has no balance, and names nothing as missing.
/// <see cref="Updates"/> tells whether they are on their way.
/// </remarks>
/// <param name="AsOf">For the current day, the time until which it counts.</param>
/// <param name="StandIn">What intervals.icu knows about a day without watch data. It counts towards nothing.</param>
public sealed record DayView(
    DateOnly Date,
    DayState State,
    IReadOnlyList<MissingSide> Missing,
    DateTimeOffset? AsOf,
    EatenView? Eaten,
    BurnedView? Burned,
    SleepView? Sleep,
    IReadOnlyList<NightView> RecentNights,
    int? Balance,
    UpdatesView Updates,
    StandInView? StandIn)
{
    public const int RecentNightCount = 7;

    public static DayView From(DayReading reading, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var (day, watch, sleepSessions, updates, standIn, otherNights) = reading;
        var sleep = SleepTotals.For(day.Date, timeZone, sleepSessions);

        var recentNights = Enumerable.Range(0, RecentNightCount)
            .Select(i => day.Date.AddDays(i - RecentNightCount + 1))
            .Select(date => SleepTotals.For(date, timeZone, sleepSessions) is { } own
                ? new NightView(date, own.NightCount > 0 ? own.NightSeconds : null)
                : otherNights?.GetValueOrDefault(date)?.SleepSeconds is { } seconds
                    ? new NightView(date, seconds, IsFromIntervals: true)
                    : new NightView(date, null))
            .ToList();

        return new DayView(
            day.Date,
            day.State,
            day.Missing,
            day.State == DayState.Current
                ? TimeZoneInfo.ConvertTime(watch?.KnownUntil is null ? now : day.Burned?.Period.End ?? now, timeZone)
                : null,
            day.Eaten is null ? null : EatenView.From(day.Eaten),
            day.Burned is null ? null : BurnedView.Create(day.Burned, timeZone),
            sleep is null ? null : SleepView.From(sleep, timeZone),
            recentNights,
            day.Balance,
            updates,
            standIn is null ? null : StandInView.From(standIn, timeZone));
    }
}

/// <remarks>A day from intervals.icu has no meals, and no more nutrients than intervals.icu says.</remarks>
public sealed record EatenView(
    int Kcal,
    decimal? Protein,
    decimal? Fat,
    decimal? Carbohydrate,
    decimal? Fiber,
    decimal? Sugars,
    decimal? Salt,
    IReadOnlyList<MealView> Meals,
    EatenSource Source)
{
    public static EatenView From(Eaten eaten)
        => new(
            eaten.Kilocalories,
            Grams(eaten.Protein),
            Grams(eaten.Fat),
            Grams(eaten.Carbohydrate),
            Grams(eaten.Total is null ? eaten.Nutrients.Fiber : null),
            Grams(eaten.Total is null ? eaten.Nutrients.Sugars : null),
            Grams(eaten.Total is null ? eaten.Nutrients.Salt : null),
            eaten.Meals.Select(meal => new MealView(
                meal.Key,
                meal.Name,
                meal.Kilocalories,
                meal.Items.Select(item => new MealItemView(item.Name, item.Kilocalories)).ToList()))
                .ToList(),
            eaten.Source);

    private static decimal? Grams(decimal? value) => value is { } grams ? Math.Round(grams, 1, MidpointRounding.AwayFromZero) : null;
}

/// <param name="Kcal">The sum of the products, which are shared out in whole kcal so that everything adds up.</param>
public sealed record MealView(string Key, string Name, int Kcal, IReadOnlyList<MealItemView> Items);

public sealed record MealItemView(string Name, int Kcal);

/// <param name="Kcal">InSamples + InWorkouts - Overlap + Resting. DailyMovement is InSamples - Overlap.</param>
/// <param name="InSamples">What the watch recorded every ten minutes, including the time of workouts.</param>
/// <param name="CountedTwice">InSamples + InWorkouts, where the time of workouts still counts twice.</param>
/// <param name="RestingPerDay">Resting energy for 24 hours, from weight, height and age.</param>
/// <param name="RestingSeconds">The time outside workouts, for which resting energy counts.</param>
/// <param name="From">When the day began.</param>
/// <param name="To">When the day ended or, for the current day, the time until which it counts.</param>
public sealed record BurnedView(
    int Kcal,
    int Resting,
    int DailyMovement,
    IReadOnlyList<BurnedWorkoutView> Workouts,
    int InSamples,
    int InWorkouts,
    int CountedTwice,
    int Overlap,
    int RestingPerDay,
    int RestingSeconds,
    DateTimeOffset From,
    DateTimeOffset To,
    IReadOnlyList<BurnedSampleView> Samples)
{
    public static BurnedView Create(Burned burned, TimeZoneInfo timeZone)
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
                w.Workout.Kilocalories is { } whole ? (int)Math.Round(whole, MidpointRounding.AwayFromZero) : null,
                w.Workout.DistanceMeters,
                w.Workout.AscentMeters,
                w.Workout.AverageHeartRate))
                .ToList(),
            burned.InSamples,
            burned.InWorkouts,
            burned.InSamples + burned.InWorkouts,
            burned.Overlap,
            (int)Math.Round(burned.RestingBasis.PerDay, MidpointRounding.AwayFromZero),
            (int)Math.Round(burned.RestingBasis.Time.TotalSeconds),
            TimeZoneInfo.ConvertTime(burned.Period.Start, timeZone),
            TimeZoneInfo.ConvertTime(burned.Period.End, timeZone),
            burned.Samples.Select(sample => new BurnedSampleView(
                (int)(sample.Time.Start - burned.Period.Start).TotalSeconds,
                (int)sample.Time.Length.TotalSeconds,
                Math.Round(sample.Kilocalories, 1),
                Math.Round(sample.DuringWorkouts, 1)))
                .ToList());
}

/// <param name="Kcal">
/// The part of the workout's energy that belongs to this day. Zero when the watch recorded no calories, in which case
/// the energy is part of daily movement.
/// </param>
/// <param name="WholeKcal">
/// The number on the watch. It is more than Kcal when the workout ran past midnight or overlapped with another one.
/// </param>
public sealed record BurnedWorkoutView(
    string Id,
    string Type,
    DateTimeOffset StartTime,
    int DurationSeconds,
    int Kcal,
    int? WholeKcal,
    double? DistanceMeters,
    double? AscentMeters,
    double? AvgHeartRate);

/// <summary>What the watch recorded in one interval, usually ten minutes long.</summary>
/// <param name="At">Seconds since the day began.</param>
/// <param name="DuringWorkouts">The part of Kcal that a workout already covers.</param>
public sealed record BurnedSampleView(int At, int Seconds, double Kcal, double DuringWorkouts);

/// <param name="Parts">Stages and naps in whole minutes. They add up to exactly Minutes.</param>
/// <param name="AwakeOutsideMinutes">Time awake that Suunto did not count into the night, if any.</param>
/// <param name="AvgHrv">In milliseconds. With several nights in one day, the values come from the longest.</param>
public sealed record SleepView(
    int Seconds,
    int NightSeconds,
    int NapSeconds,
    int Minutes,
    IReadOnlyList<SleepPart> Parts,
    int? AwakeOutsideMinutes,
    IReadOnlyList<SleepSessionView> Sessions,
    double? AvgHrv,
    double? LowestHeartRate)
{
    public static SleepView From(SleepTotals sleep, TimeZoneInfo timeZone)
    {
        var longest = sleep.Nights.MaxBy(night => night.Duration);
        return new(
            sleep.Seconds,
            sleep.NightSeconds,
            sleep.NapSeconds,
            sleep.Minutes,
            sleep.Parts,
            sleep.AwakeOutside is { } awake ? (int)Math.Round(awake.TotalMinutes) : null,
            sleep.Nights.Concat(sleep.Naps).Select(session => new SleepSessionView(
                TimeZoneInfo.ConvertTime(session.Start, timeZone), TimeZoneInfo.ConvertTime(session.End, timeZone), session.IsNap))
                .ToList(),
            Rounded(longest?.AverageHrv),
            Rounded(longest?.LowestHeartRate));

        static double? Rounded(double? value) => value is { } number ? Math.Round(number) : null;
    }
}

public sealed record SleepSessionView(DateTimeOffset Start, DateTimeOffset End, bool IsNap);

public sealed record NightView(DateOnly Date, int? Seconds, bool IsFromIntervals = false);

/// <param name="Night">Null when Suunto has the night, or intervals.icu does not.</param>
public sealed record StandInView(IReadOnlyList<StandInWorkoutView> Workouts, StandInNightView? Night)
{
    public static StandInView From(WatchStandIn standIn, TimeZoneInfo timeZone)
        => new(
            standIn.FromSuunto.Select(w => new StandInWorkoutView(
                w.Id,
                w.Type,
                TimeZoneInfo.ConvertTime(w.StartedAt, timeZone),
                w.DurationSeconds,
                w.Kilocalories is { } energy ? (int)Math.Round(energy, MidpointRounding.AwayFromZero) : null,
                w.DistanceMeters,
                w.AscentMeters,
                w.AverageHeartRate,
                IsFromIntervals: false))
            .Concat(standIn.FromIntervals.Select(w => new StandInWorkoutView(
                w.Id,
                w.Type,
                TimeZoneInfo.ConvertTime(w.StartedAt, timeZone),
                w.DurationSeconds,
                w.Kilocalories,
                w.DistanceMeters,
                w.AscentMeters,
                w.AverageHeartRate,
                IsFromIntervals: true)))
            .OrderBy(w => w.StartTime)
            .ToList(),
            standIn.Night is { } night
                ? new StandInNightView(night.SleepSeconds, night.Hrv is { } hrv ? Math.Round(hrv) : null, night.RestingHeartRate)
                : null);
}

/// <param name="Kcal">As the service shows it. It is part of no sum.</param>
public sealed record StandInWorkoutView(
    string Id,
    string Type,
    DateTimeOffset StartTime,
    int DurationSeconds,
    int? Kcal,
    double? DistanceMeters,
    double? AscentMeters,
    double? AvgHeartRate,
    bool IsFromIntervals);

/// <summary>A night without a beginning and an end, because intervals.icu does not say them.</summary>
public sealed record StandInNightView(int? Seconds, double? Hrv, int? RestingHeartRate);
