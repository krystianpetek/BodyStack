using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Days;

/// <summary>Reads a whole year of days for one picture.</summary>
public sealed class YearReader(DayReader days, AppDbContext db, IntervalsHistory intervals, ConnectionStore connections, DemoAnswers demo, TimeProvider clock)
{
    private const int Months = 12;

    /// <param name="year">Left out, it is the current month and the eleven before it.</param>
    public Task<YearView> ReadAsync(Account account, int? year, CancellationToken cancellationToken)
        => demo.GetAsync(account, ("year", year), () => CreateAsync(account, year, cancellationToken), cancellationToken);

    private async Task<YearView> CreateAsync(Account account, int? year, CancellationToken cancellationToken)
    {
        var today = DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());
        var from = year is { } chosen ? new DateOnly(chosen, 1, 1) : new DateOnly(today.Year, today.Month, 1).AddMonths(1 - Months);
        var to = year is null ? new YearMonth(today.Year, today.Month).LastDay : new DateOnly(year.Value, 12, 31);

        // Nothing has happened after today, so those days are not worth reading.
        var (range, watch, updates) = await days.ReadRangeAsync(account, from, to < today ? to : today, cancellationToken);
        return YearView.Create(year, await FindYearsAsync(account, watch, cancellationToken), from, to, range, updates);
    }

    private async Task<IReadOnlyList<int>> FindYearsAsync(Account account, WatchData? watch, CancellationToken cancellationToken)
    {
        var withMeals = await db.Database.SqlQuery<int>(
            $"""
            SELECT DISTINCT extract(year FROM "Date")::int AS "Value" FROM "EatenDays"
            WHERE "AccountId" = {account.Id} AND jsonb_path_exists("Meals", '$[*].Items[*]')
            """).ToListAsync(cancellationToken);

        // With Fitatu working, the numbers from intervals.icu are not used, so they do not make a year either.
        var withTotals = await connections.GetStatusAsync(account.Id, ConnectionService.Fitatu, cancellationToken) == ConnectionStatus.Connected
            ? []
            : await intervals.GetYearsWithFoodAsync(account.Id, cancellationToken);
        return withMeals.Union(withTotals).Union(FindWatchYears(account, watch)).Order().ToList();
    }

    private IEnumerable<int> FindWatchYears(Account account, WatchData? watch)
    {
        if (watch?.FirstMoment is not { } first)
        {
            return [];
        }

        var timeZone = account.GetTimeZone();
        var firstYear = DayCalendar.DateOf(first, timeZone).Year;
        var lastYear = DayCalendar.DateOf(clock.GetUtcNow(), timeZone).Year;
        return Enumerable.Range(firstYear, Math.Max(0, lastYear - firstYear + 1)).Where(year =>
        {
            var whole = new TimeRange(
                DayCalendar.RangeOf(new DateOnly(year, 1, 1), timeZone).Start, DayCalendar.RangeOf(new DateOnly(year, 12, 31), timeZone).End);
            return watch.ActivityDuring(whole).Count > 0 || watch.Workouts.Any(workout => workout.Time.Overlaps(whole));
        }).ToList();
    }
}
