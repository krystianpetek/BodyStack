using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Races;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Application.Days;

/// <summary>Up to twelve months at once, with only what the picture of a year needs.</summary>
/// <param name="Year">Null for the last twelve months.</param>
/// <param name="Years">Calendar years with any data, oldest first.</param>
/// <param name="From">The first day of the picture. The first day with data can be later.</param>
/// <param name="Days">From the first day with data until today or the end of the year. Empty without any data.</param>
public sealed record YearView(
    int? Year, IReadOnlyList<int> Years, DateOnly From, DateOnly To, IReadOnlyList<YearDayView> Days, YearSummaryView Summary,
    UpdatesView Updates)
{
    public static YearView Create(int? year, IReadOnlyList<int> years, DateOnly from, DateOnly to, IReadOnlyList<Day> days, UpdatesView updates)
    {
        var known = days
            .SkipWhile(day => day.Eaten is null && day.Burned is null)
            .Where(day => day.State != DayState.Future)
            .Select(YearDayView.From)
            .ToList();
        return new YearView(year, years, from, to, known, YearSummaryView.From(known, days.Count(day => day.Eaten?.Source == EatenSource.Intervals)), updates);
    }
}

/// <param name="Pending">Not everything about the day was fetched yet, so nobody knows whether anything is missing.</param>
/// <param name="Run">Metres of the longest run that started on the day. Null without one.</param>
public sealed record YearDayView(
    DateOnly Date, DayState State, IReadOnlyList<MissingSide> Missing, bool Pending, int? Eaten, int? Burned, int? Balance, int? Run)
{
    public const int LongRunMeters = 15_000;

    public static YearDayView From(Day day)
        => new(
            day.Date,
            day.State,
            day.Missing,
            day.IsPending,
            day.EatenKilocalories,
            day.Burned?.Kilocalories,
            day.Balance,
            LongestRun(day.Burned));

    private static int? LongestRun(Burned? burned)
        => burned?.Workouts
            .Select(workout => workout.Workout)
            .Where(workout => Runner.IsRun(workout.Type) && workout.DistanceMeters > 0 && workout.Start >= burned.Period.Start)
            .Max(workout => (int?)Math.Round(workout.DistanceMeters!.Value));
}

/// <summary>Counts of days for the filters, and averages over the complete days.</summary>
public sealed record YearSummaryView(int Complete, int Deficit, int Surplus, int LongRuns, int Gaps, int EatenFromIntervals, int? AverageEaten, int? AverageBurned)
{
    public static YearSummaryView From(IReadOnlyList<YearDayView> days, int eatenFromIntervals)
    {
        var complete = days.Where(day => day.State == DayState.Complete).ToList();
        return new YearSummaryView(
            complete.Count,
            complete.Count(day => day.Balance < 0),
            complete.Count(day => day.Balance > 0),
            days.Count(day => day.Run > YearDayView.LongRunMeters),
            days.Count(day => day.State == DayState.Incomplete && !day.Pending),
            eatenFromIntervals,
            Average(day => day.Eaten!.Value),
            Average(day => day.Burned!.Value));

        int? Average(Func<YearDayView, int> energy)
            => complete.Count == 0 ? null : (int)Math.Round(complete.Average(energy), MidpointRounding.AwayFromZero);
    }
}
