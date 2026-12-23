using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Connections;

/// <summary>
/// An account's nights and workouts, kept in the database so that they can be compared over a long time. Samples of
/// activity are not kept.
/// </summary>
public sealed class WatchHistory(AppDbContext db, SuuntoWatch suunto)
{
    /// <summary>Nights and naps that belong to the given days, oldest first.</summary>
    /// <remarks>Up to date when Suunto can be asked. Otherwise as it was the last time it could.</remarks>
    public async Task<IReadOnlyList<SleepRecord>> GetSleepAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        await TryUpdateAsync(account, cancellationToken);
        return await db.Sleep.AsNoTracking()
            .Where(s => s.AccountId == account.Id && s.Date >= from && s.Date <= to)
            .OrderBy(s => s.StartedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Workouts that started on the given days, oldest first.</summary>
    /// <inheritdoc cref="GetSleepAsync" path="/remarks"/>
    public async Task<IReadOnlyList<WorkoutRecord>> GetWorkoutsAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        await TryUpdateAsync(account, cancellationToken);
        return await db.Workouts.AsNoTracking()
            .Where(w => w.AccountId == account.Id && w.Date >= from && w.Date <= to)
            .OrderBy(w => w.StartedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Makes the stored nights and workouts the same as the watch data, which always holds the whole history.</summary>
    internal static async Task StoreAsync(AppDbContext db, Account account, WatchData watch, CancellationToken cancellationToken)
    {
        var timeZone = account.GetTimeZone();

        var sleep = watch.Sleep
            .Select(s => SleepRecord.From(account.Id, DayCalendar.DateOf(s.End, timeZone), s))
            .OrderByDescending(s => s.DurationSeconds)
            .DistinctBy(s => (s.StartedAt, s.IsNap))
            .ToDictionary(s => (s.StartedAt, s.IsNap));
        var workouts = watch.Workouts
            .Select(w => WorkoutRecord.From(account.Id, DayCalendar.DateOf(w.Start, timeZone), timeZone, w))
            .DistinctBy(w => w.Id)
            .ToDictionary(w => w.Id);

        // Almost all of it is stored already, so only the differences are written.
        await ReplaceAsync(db, db.Sleep.Where(s => s.AccountId == account.Id), s => (s.StartedAt, s.IsNap), sleep, cancellationToken);
        await ReplaceAsync(db, db.Workouts.Where(w => w.AccountId == account.Id), w => w.Id, workouts, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // Years of nights would otherwise slow down whatever else the same request saves.
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.Entity is SleepRecord or WorkoutRecord).ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private static async Task ReplaceAsync<TRecord, TKey>(
        AppDbContext db, IQueryable<TRecord> stored, Func<TRecord, TKey> keyOf, Dictionary<TKey, TRecord> current, CancellationToken cancellationToken)
        where TRecord : class
        where TKey : notnull
    {
        foreach (var record in await stored.ToListAsync(cancellationToken))
        {
            if (current.Remove(keyOf(record), out var newer))
            {
                // Marks only the values that differ.
                db.Entry(record).CurrentValues.SetValues(newer);
            }
            else
            {
                db.Remove(record);
            }
        }

        db.AddRange(current.Values);
    }

    private async Task TryUpdateAsync(Account account, CancellationToken cancellationToken)
    {
        try
        {
            await suunto.TryGetDataAsync(account, cancellationToken);
        }
        catch (ServiceUnavailableException)
        {
            // What is stored is still true, only not the newest.
        }
    }
}
