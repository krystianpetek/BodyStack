using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Imports;

namespace BodyStack.Server.Application.Imports;

/// <summary>How far the import of an account's history is. Sent both as an answer and as live progress.</summary>
/// <param name="Status">none, running, stopped, failed or finished.</param>
/// <param name="Month">The month being fetched, as yyyy-MM.</param>
/// <param name="DaysDone">Days of that month that are done, out of <paramref name="DaysTotal"/>.</param>
/// <param name="MonthsTotal">Months back to the first one with watch data. Null when nobody knows how many are left.</param>
/// <param name="FirstMealDate">The first day with meals found so far.</param>
/// <param name="Error">Stable code of the reason it gave up.</param>
public sealed record HistoryImportView(
    string Status,
    string? Month = null,
    int DaysDone = 0,
    int DaysTotal = 0,
    int MonthsDone = 0,
    int? MonthsTotal = null,
    DateOnly? FirstWatchDate = null,
    DateOnly? FirstMealDate = null,
    string? Error = null)
{
    public static HistoryImportView From(HistoryImport? import)
    {
        if (import is null)
        {
            return new HistoryImportView("none");
        }

        var month = new YearMonth(import.NextDate.Year, import.NextDate.Month);
        var newestInMonth = import.NewestDate < month.LastDay ? import.NewestDate : month.LastDay;
        var isCurrentKnown = import.FirstWatchDate is { } first && import.NextDate >= first;

        return new HistoryImportView(
            import.Status.ToString().ToLowerInvariant(),
            month.ToString(),
            DaysDone: newestInMonth.DayNumber - import.NextDate.DayNumber,
            DaysTotal: newestInMonth.Day,
            MonthsDone: MonthsBetween(import.NextDate, import.NewestDate),
            MonthsTotal: isCurrentKnown ? MonthsBetween(import.FirstWatchDate!.Value, import.NewestDate) + 1 : null,
            import.FirstWatchDate,
            import.FirstMealDate,
            import.ErrorCode);
    }

    private static int MonthsBetween(DateOnly from, DateOnly to) => ((to.Year - from.Year) * 12) + to.Month - from.Month;
}
