using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Intervals;
using BodyStack.Server.Domain.Weights;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Connections;

/// <summary>What has arrived from intervals.icu, for the line on the page with connections.</summary>
public enum IntervalsArrival
{
    Weight,
    Eaten,
    Sleep,
    Hrv,
    RestingHeartRate,
    Workouts,
    Races,
}

/// <summary>What is stored from an account's intervals.icu, besides the weights. <see cref="IntervalsData"/> brings newer.</summary>
public sealed class IntervalsHistory(AppDbContext db)
{
    public async Task<IReadOnlyDictionary<DateOnly, IntervalsDay>> GetDaysAsync(
        Guid accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => await db.IntervalsDays.AsNoTracking()
            .Where(day => day.AccountId == accountId && day.Date >= from && day.Date <= to)
            .ToDictionaryAsync(day => day.Date, cancellationToken);

    /// <returns>Oldest first.</returns>
    public async Task<IReadOnlyList<IntervalsWorkout>> GetWorkoutsAsync(
        Guid accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => await db.IntervalsWorkouts.AsNoTracking()
            .Where(workout => workout.AccountId == accountId && workout.Date >= from && workout.Date <= to)
            .OrderBy(workout => workout.StartedAt)
            .ToListAsync(cancellationToken);

    /// <summary>Calendar years in which something was eaten according to intervals.icu.</summary>
    public async Task<IReadOnlyList<int>> GetYearsWithFoodAsync(Guid accountId, CancellationToken cancellationToken)
        => await db.IntervalsDays
            .Where(day => day.AccountId == accountId && day.Kilocalories != null)
            .Select(day => day.Date.Year)
            .Distinct()
            .ToListAsync(cancellationToken);

    public Task<bool> HasFoodAsync(Guid accountId, CancellationToken cancellationToken)
        => db.IntervalsDays.AnyAsync(day => day.AccountId == accountId && day.Kilocalories != null, cancellationToken);

    /// <summary>When each kind was last stored. A kind that never was is left out.</summary>
    public async Task<IReadOnlyDictionary<IntervalsKind, DateTimeOffset>> GetFetchTimesAsync(Guid accountId, CancellationToken cancellationToken)
        => await db.IntervalsFetches.AsNoTracking()
            .Where(fetch => fetch.AccountId == accountId)
            .ToDictionaryAsync(fetch => fetch.Kind, fetch => fetch.FetchedAt, cancellationToken);

    public async Task<IReadOnlyList<IntervalsArrival>> GetArrivedAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var days = db.IntervalsDays.Where(day => day.AccountId == accountId);
        var arrived = new List<IntervalsArrival>();
        await AddAsync(IntervalsArrival.Weight, db.Weights.Where(w => w.AccountId == accountId && w.Source == WeightSource.Intervals));
        await AddAsync(IntervalsArrival.Eaten, days.Where(day => day.Kilocalories != null));
        await AddAsync(IntervalsArrival.Sleep, days.Where(day => day.SleepSeconds != null));
        await AddAsync(IntervalsArrival.Hrv, days.Where(day => day.Hrv != null));
        await AddAsync(IntervalsArrival.RestingHeartRate, days.Where(day => day.RestingHeartRate != null));
        await AddAsync(IntervalsArrival.Workouts, db.IntervalsWorkouts.Where(workout => workout.AccountId == accountId));
        await AddAsync(IntervalsArrival.Races, db.PlannedRaces.Where(race => race.AccountId == accountId));
        return arrived;

        async Task AddAsync<T>(IntervalsArrival what, IQueryable<T> records)
        {
            if (await records.AnyAsync(cancellationToken))
            {
                arrived.Add(what);
            }
        }
    }

    /// <summary>Makes the days from one on the same as in intervals.icu.</summary>
    internal async Task StoreDaysAsync(
        Guid accountId, DateOnly from, IEnumerable<IntervalsDay> days, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await StoredRecords.ReplaceAsync(
            db,
            db.IntervalsDays.Where(day => day.AccountId == accountId && day.Date >= from),
            day => day.Date,
            days.Where(day => !day.IsEmpty).Select(day => day with { AccountId = accountId }).ToDictionary(day => day.Date),
            cancellationToken);
        await SaveAsync(accountId, IntervalsKind.Days, now, cancellationToken);
    }

    /// <inheritdoc cref="StoreDaysAsync"/>
    internal async Task StoreWorkoutsAsync(
        Account account, DateOnly from, IEnumerable<IntervalsWorkout> workouts, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var timeZone = account.GetTimeZone();
        var current = workouts
            .Select(workout => workout with { AccountId = account.Id, Date = DayCalendar.DateOf(workout.StartedAt, timeZone) })
            .ToDictionary(workout => workout.Id);

        // One whose start was corrected can be stored with a date from before the range.
        var ids = current.Keys.ToList();
        await StoredRecords.ReplaceAsync(
            db,
            db.IntervalsWorkouts.Where(workout => workout.AccountId == account.Id && (workout.Date >= from || ids.Contains(workout.Id))),
            workout => workout.Id,
            current,
            cancellationToken);
        await SaveAsync(account.Id, IntervalsKind.Workouts, now, cancellationToken);
    }

    /// <summary>
    /// Makes the planned races from a day on the same as in the calendar there. What the person decided about them stays,
    /// and the person's own races are not touched.
    /// </summary>
    internal async Task StoreRacesAsync(
        Guid accountId, DateOnly from, IEnumerable<PlannedRace> races, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var known = await db.PlannedRaces.AsNoTracking().Where(race => race.AccountId == accountId).ToDictionaryAsync(race => race.Id, cancellationToken);
        var current = races.Select(race =>
        {
            var before = known.GetValueOrDefault(race.Id);
            return race with { AccountId = accountId, RaceId = before?.RaceId, IsSeparate = before?.IsSeparate ?? false };
        }).ToDictionary(race => race.Id);

        var ids = current.Keys.ToList();
        await StoredRecords.ReplaceAsync(
            db,
            db.PlannedRaces.Where(race => race.AccountId == accountId && (race.Date >= from || ids.Contains(race.Id))),
            race => race.Id,
            current,
            cancellationToken);
        await SaveAsync(accountId, IntervalsKind.Races, now, cancellationToken);
    }

    /// <summary>Makes the next fetch bring the whole history. What is stored stays until then.</summary>
    internal Task ForgetFetchTimesAsync(Guid accountId, CancellationToken cancellationToken)
        => db.IntervalsFetches.Where(fetch => fetch.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);

    internal async Task DeleteAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await ForgetFetchTimesAsync(accountId, cancellationToken);
        await db.IntervalsDays.Where(day => day.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await db.IntervalsWorkouts.Where(workout => workout.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await db.PlannedRaces.Where(race => race.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
    }

    private async Task SaveAsync(Guid accountId, IntervalsKind kind, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var fetch = await db.IntervalsFetches.FindAsync([accountId, kind], cancellationToken);
        if (fetch is null)
        {
            fetch = new IntervalsFetch { AccountId = accountId, Kind = kind };
            db.IntervalsFetches.Add(fetch);
        }

        fetch.FetchedAt = now;
        await StoredRecords.SaveAsync(db, cancellationToken);
    }
}
