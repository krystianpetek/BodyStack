using System.Globalization;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;

namespace BodyStack.Server.Application.Tracking;

public sealed class GenerateDailyTrackingExportUseCase(DayReader days)
{
    /// <summary>One entry per day, oldest first. Bodyweight and note stay empty for the person to fill in.</summary>
    public async Task<IReadOnlyList<DailyTrackingEntry>> ExecuteAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var timeZone = account.GetTimeZone();
        var (range, watch, _) = await days.ReadRangeAsync(account, from, to, cancellationToken, isForFile: true);

        var stepsByDate = (watch?.Activity ?? [])
            .GroupBy(sample => DayCalendar.DateOf(sample.Start, timeZone))
            .ToDictionary(group => group.Key, group => group.Sum(sample => sample.Steps));

        return range.Select(day => new DailyTrackingEntry(
            day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            stepsByDate.TryGetValue(day.Date, out var steps) ? steps : null,
            day.State == DayState.Future ? null : day.EatenKilocalories,
            day.Burned?.Kilocalories,
            SleepTotals.For(day.Date, timeZone, watch?.Sleep ?? [])?.Seconds / 3600.0,
            Bodyweight: null,
            Note: null,
            IsComplete: day.State == DayState.Complete,
            IsCurrent: day.State == DayState.Current))
            .ToList();
    }
}
