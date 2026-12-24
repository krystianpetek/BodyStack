using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Days;

namespace BodyStack.Server.Application.Days;

/// <summary>One month as the client sees it. All energy is in whole kcal.</summary>
public sealed record MonthView(string Month, IReadOnlyList<MonthDayView> Days, MonthAveragesView? Averages, UpdatesView Updates)
{
    public static MonthView From(YearMonth month, IReadOnlyList<Day> days, UpdatesView updates)
    {
        var runningBalance = 0;
        var dayViews = days.Select(day => new MonthDayView(
            day.Date,
            day.State,
            day.Missing,
            day.IsPending,
            day.EatenKilocalories,
            day.Eaten?.Source,
            day.Burned?.Kilocalories,
            day.Balance,
            runningBalance += day.Balance ?? 0))
            .ToList();

        return new MonthView(month.ToString(), dayViews, MonthAveragesView.From(days), updates);
    }
}

/// <param name="Pending">Not everything about the day was fetched yet, so nobody knows whether anything is missing.</param>
/// <param name="RunningBalance">Sum of the balances of complete days up to and including this day.</param>
public sealed record MonthDayView(
    DateOnly Date,
    DayState State,
    IReadOnlyList<MissingSide> Missing,
    bool Pending,
    int? Eaten,
    EatenSource? EatenSource,
    int? Burned,
    int? Balance,
    int RunningBalance);

public sealed record MonthAveragesView(int Days, int Eaten, int Burned, int Balance)
{
    public static MonthAveragesView? From(IEnumerable<Day> days)
    {
        var complete = days.Where(day => day.State == DayState.Complete).ToList();
        if (complete.Count == 0)
        {
            return null;
        }

        var eaten = Average(day => day.EatenKilocalories!.Value);
        var burned = Average(day => day.Burned!.Kilocalories);
        return new MonthAveragesView(complete.Count, eaten, burned, eaten - burned);

        int Average(Func<Day, int> energy) => (int)Math.Round(complete.Average(energy), MidpointRounding.AwayFromZero);
    }
}
