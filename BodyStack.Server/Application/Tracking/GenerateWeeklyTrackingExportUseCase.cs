using System.Globalization;

namespace BodyStack.Server.Application.Tracking;

public sealed class GenerateWeeklyTrackingExportUseCase
{
    private readonly GenerateDailyTrackingExportUseCase _dailyUseCase;

    public GenerateWeeklyTrackingExportUseCase(GenerateDailyTrackingExportUseCase dailyUseCase)
    {
        _dailyUseCase = dailyUseCase;
    }

    /// <summary>
    /// Generates weekly aggregated tracking entries for the given date range.
    /// The range is snapped to full ISO weeks (Monday–Sunday).
    /// </summary>
    public async Task<IReadOnlyList<WeeklyTrackingEntry>> ExecuteAsync(
        string sttAuthorization,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        if (from > to)
        {
            return [];
        }

        var snappedFrom = SnapToMonday(from);
        var snappedTo = SnapToSunday(to);

        var dailyEntries = await _dailyUseCase.ExecuteAsync(sttAuthorization, snappedFrom, snappedTo, cancellationToken);

        return AggregateByIsoWeek(dailyEntries);
    }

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

            // Steps
            var daysWithSteps = days.Where(d => d.Steps.HasValue).ToList();
            int? totalSteps = daysWithSteps.Count > 0 ? daysWithSteps.Sum(d => d.Steps!.Value) : null;
            double? avgSteps = daysWithSteps.Count > 0 ? (double)daysWithSteps.Sum(d => d.Steps!.Value) / daysWithSteps.Count : null;

            // Calories eaten (Fitatu)
            var daysWithCalories = days.Where(d => d.Calories.HasValue).ToList();
            decimal? totalCaloriesEaten = daysWithCalories.Count > 0 ? daysWithCalories.Sum(d => d.Calories!.Value) : null;
            decimal? avgCaloriesEaten = daysWithCalories.Count > 0 ? daysWithCalories.Sum(d => d.Calories!.Value) / daysWithCalories.Count : null;

            // Calories burned (Suunto DailySummary)
            var daysWithBurned = days.Where(d => d.Burned.HasValue).ToList();
            double? totalCaloriesBurned = daysWithBurned.Count > 0 ? daysWithBurned.Sum(d => d.Burned!.Value) : null;
            double? avgCaloriesBurned = daysWithBurned.Count > 0 ? daysWithBurned.Sum(d => d.Burned!.Value) / daysWithBurned.Count : null;

            // Sleep
            var daysWithSleep = days.Where(d => d.SleepHours.HasValue).ToList();
            double? totalSleepHours = daysWithSleep.Count > 0 ? daysWithSleep.Sum(d => d.SleepHours!.Value) : null;
            double? avgSleepHours = daysWithSleep.Count > 0 ? daysWithSleep.Sum(d => d.SleepHours!.Value) / daysWithSleep.Count : null;

            result.Add(new WeeklyTrackingEntry(
                WeekStart: weekStart.ToString("yyyy-MM-dd"),
                WeekEnd: weekEnd.ToString("yyyy-MM-dd"),
                IsoYear: isoYear,
                IsoWeek: isoWeek,
                DaysWithData: daysWithData,
                TotalSteps: totalSteps,
                AvgSteps: avgSteps,
                TotalCaloriesEaten: totalCaloriesEaten,
                AvgCaloriesEaten: avgCaloriesEaten,
                TotalCaloriesBurned: totalCaloriesBurned,
                AvgCaloriesBurned: avgCaloriesBurned,
                TotalSleepHours: totalSleepHours,
                AvgSleepHours: avgSleepHours));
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
