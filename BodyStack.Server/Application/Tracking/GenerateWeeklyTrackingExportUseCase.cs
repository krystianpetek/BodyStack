using System.Globalization;
using BodyStack.Server.Domain.Accounts;

namespace BodyStack.Server.Application.Tracking;

public sealed class GenerateWeeklyTrackingExportUseCase(GenerateDailyTrackingExportUseCase dailyUseCase)
{
    /// <summary>
    /// Generates weekly aggregated tracking entries for the given date range.
    /// The range is snapped to full ISO weeks (Monday–Sunday).
    /// </summary>
    public async Task<IReadOnlyList<WeeklyTrackingEntry>> ExecuteAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (from > to)
        {
            return [];
        }

        var dailyEntries = await dailyUseCase.ExecuteAsync(account, SnapToMonday(from), SnapToSunday(to), cancellationToken);

        return AggregateByIsoWeek(dailyEntries);
    }

    /// <remarks>Totals include every day with a value. Averages leave out the current day, and calorie averages also leave out incomplete days.</remarks>
    public static IReadOnlyList<WeeklyTrackingEntry> AggregateByIsoWeek(IEnumerable<DailyTrackingEntry> dailyEntries)
    {
        var grouped = dailyEntries
            .Select(e => (Entry: e, Date: DateOnly.ParseExact(e.Date, "yyyy-MM-dd")))
            .GroupBy(x => (IsoYear: ISOWeek.GetYear(x.Date.ToDateTime(TimeOnly.MinValue)), IsoWeek: ISOWeek.GetWeekOfYear(x.Date.ToDateTime(TimeOnly.MinValue))))
            .OrderBy(g => g.Key.IsoYear)
            .ThenBy(g => g.Key.IsoWeek);

        var result = new List<WeeklyTrackingEntry>();

        foreach (var week in grouped)
        {
            var days = week.Select(x => x.Entry).ToList();
            var (isoYear, isoWeek) = week.Key;

            // Compute week_start (Monday) and week_end (Sunday) from ISO year/week
            var weekStart = ISOWeek.ToDateTime(isoYear, isoWeek, DayOfWeek.Monday);
            var weekEnd = ISOWeek.ToDateTime(isoYear, isoWeek, DayOfWeek.Sunday);

            var daysWithData = days.Count(d => d.Steps.HasValue || d.Calories.HasValue || d.Burned.HasValue || d.SleepHours.HasValue);

            var finished = days.Where(d => !d.IsCurrent).ToList();
            var complete = finished.Where(d => d.IsComplete).ToList();

            // Sum() treats nulls as zero, so ask first whether the week has any value at all.
            int? totalSteps = days.Any(d => d.Steps.HasValue) ? days.Sum(d => d.Steps) : null;
            decimal? totalCaloriesEaten = days.Any(d => d.Calories.HasValue) ? days.Sum(d => d.Calories) : null;
            double? totalCaloriesBurned = days.Any(d => d.Burned.HasValue) ? days.Sum(d => d.Burned) : null;
            double? totalSleepHours = days.Any(d => d.SleepHours.HasValue) ? days.Sum(d => d.SleepHours) : null;

            result.Add(new WeeklyTrackingEntry(
                WeekStart: weekStart.ToString("yyyy-MM-dd"),
                WeekEnd: weekEnd.ToString("yyyy-MM-dd"),
                IsoYear: isoYear,
                IsoWeek: isoWeek,
                DaysWithData: daysWithData,
                TotalSteps: totalSteps,
                AvgSteps: finished.Average(d => d.Steps),
                TotalCaloriesEaten: totalCaloriesEaten,
                AvgCaloriesEaten: complete.Average(d => d.Calories),
                TotalCaloriesBurned: totalCaloriesBurned,
                AvgCaloriesBurned: complete.Average(d => d.Burned),
                TotalSleepHours: totalSleepHours,
                AvgSleepHours: finished.Average(d => d.SleepHours)));
        }

        return result;
    }

    /// <summary>Returns the Monday of the ISO week containing the given date.</summary>
    public static DateOnly SnapToMonday(DateOnly date)
    {
        var dt = date.ToDateTime(TimeOnly.MinValue);
        var isoYear = ISOWeek.GetYear(dt);
        var isoWeek = ISOWeek.GetWeekOfYear(dt);
        var monday = ISOWeek.ToDateTime(isoYear, isoWeek, DayOfWeek.Monday);
        return DateOnly.FromDateTime(monday);
    }

    /// <summary>Returns the Sunday of the ISO week containing the given date.</summary>
    public static DateOnly SnapToSunday(DateOnly date)
    {
        var dt = date.ToDateTime(TimeOnly.MinValue);
        var isoYear = ISOWeek.GetYear(dt);
        var isoWeek = ISOWeek.GetWeekOfYear(dt);
        var sunday = ISOWeek.ToDateTime(isoYear, isoWeek, DayOfWeek.Sunday);
        return DateOnly.FromDateTime(sunday);
    }
}
