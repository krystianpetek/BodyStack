using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Integrations.Demo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BodyStack.Server.Application.Days;

/// <summary>Reads a whole year of days for one picture.</summary>
public sealed class YearReader(DayReader days, AppDbContext db, AccountLocks locks, IMemoryCache cache, TimeProvider clock)
{
    private const int Months = 12;

    private sealed record CacheKey(Guid AccountId, int? Year);

    private sealed record CacheEntry(DateTimeOffset FreshUntil, YearView View);

    /// <param name="year">Left out, it is the current month and the eleven before it.</param>
    /// <remarks>
    /// A year takes a few hundred times the work of a day. All visitors of the demo see the same one, so it is put
    /// together only when the story has changed. Other accounts always get what is stored now.
    /// </remarks>
    public async Task<YearView> ReadAsync(Account account, int? year, CancellationToken cancellationToken)
    {
        if (!account.IsDemo)
        {
            return await CreateAsync(account, year, cancellationToken);
        }

        var key = new CacheKey(account.Id, year);
        if (Find(key) is { } ready)
        {
            return ready;
        }

        // The others wait for the first one instead of doing the same work.
        using var _ = await locks.AcquireAsync(account.Id, "year", cancellationToken);
        if (Find(key) is { } readyByNow)
        {
            return readyByNow;
        }

        var now = clock.GetUtcNow();
        var nextMeal = new DemoStory(account.GetTimeZone(), clock).GetNextChange();
        var nextSample = DemoStory.NextSampleAfter(now);
        var freshUntil = nextMeal < nextSample ? nextMeal : nextSample;

        var view = await CreateAsync(account, year, cancellationToken);
        cache.Set(key, new CacheEntry(freshUntil, view), freshUntil - now);
        return view;
    }

    private YearView? Find(CacheKey key)
        => cache.TryGetValue(key, out CacheEntry? entry) && clock.GetUtcNow() < entry!.FreshUntil ? entry.View : null;

    private async Task<YearView> CreateAsync(Account account, int? year, CancellationToken cancellationToken)
    {
        var today = DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());
        var from = year is { } chosen ? new DateOnly(chosen, 1, 1) : new DateOnly(today.Year, today.Month, 1).AddMonths(1 - Months);
        var to = year is null ? new YearMonth(today.Year, today.Month).LastDay : new DateOnly(year.Value, 12, 31);

        // Nothing has happened after today, so those days are not worth reading.
        var (range, watch) = await days.ReadRangeAsync(account, from, to < today ? to : today, cancellationToken);
        return YearView.Create(year, await FindYearsAsync(account, watch, cancellationToken), from, to, range);
    }

    private async Task<IReadOnlyList<int>> FindYearsAsync(Account account, WatchData? watch, CancellationToken cancellationToken)
    {
        var withMeals = await db.Database.SqlQuery<int>(
            $"""
            SELECT DISTINCT extract(year FROM "Date")::int AS "Value" FROM "EatenDays"
            WHERE "AccountId" = {account.Id} AND jsonb_path_exists("Meals", '$[*].Items[*]')
            """).ToListAsync(cancellationToken);
        return withMeals.Union(FindWatchYears(account, watch)).Order().ToList();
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
