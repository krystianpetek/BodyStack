using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Connections;

/// <summary>
/// An account's watch data in the database. Nights and workouts are rows, so that they can be compared over a long time.
/// Samples are packed by month and only ever read all together (ADR 0009).
/// </summary>
public sealed class WatchHistory(AppDbContext db)
{
    /// <summary>Nights and naps that belong to the given days, oldest first.</summary>
    /// <remarks>As they were the last time Suunto answered. <see cref="SuuntoWatch"/> brings newer ones.</remarks>
    public async Task<IReadOnlyList<SleepRecord>> GetSleepAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => await db.Sleep.AsNoTracking()
            .Where(s => s.AccountId == account.Id && s.Date >= from && s.Date <= to)
            .OrderBy(s => s.StartedAt)
            .ToListAsync(cancellationToken);

    /// <summary>Workouts that started on the given days, oldest first.</summary>
    /// <inheritdoc cref="GetSleepAsync" path="/remarks"/>
    public async Task<IReadOnlyList<WorkoutRecord>> GetWorkoutsAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => await db.Workouts.AsNoTracking()
            .Where(w => w.AccountId == account.Id && w.Date >= from && w.Date <= to)
            .OrderBy(w => w.StartedAt)
            .ToListAsync(cancellationToken);

    /// <summary>Makes what is stored the same as the watch data, which always holds the whole history.</summary>
    /// <returns>The watch data exactly as it will be read back.</returns>
    internal static async Task<WatchData> StoreAsync(
        AppDbContext db, Account account, DateTimeOffset connectedAt, DateTimeOffset fetchedAt, WatchData watch, CancellationToken cancellationToken)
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

        await StoredRecords.ReplaceAsync(db, db.Sleep.Where(s => s.AccountId == account.Id), s => (s.StartedAt, s.IsNap), new(sleep), cancellationToken);
        await StoredRecords.ReplaceAsync(db, db.Workouts.Where(w => w.AccountId == account.Id), w => w.Id, new(workouts), cancellationToken);
        if (account.IsDemo)
        {
            // Its watch makes everything up faster than it could be read.
            await StoredRecords.SaveAsync(db, cancellationToken);
            return watch;
        }

        await StoreSamplesAsync(db, account.Id, watch.Activity, cancellationToken);
        await StoreExportAsync(db, account.Id, connectedAt, fetchedAt, watch.Profile, cancellationToken);
        await StoredRecords.SaveAsync(db, cancellationToken);

        // Seconds are rounded on the way into the database. What is shown now has to be what is shown after a restart.
        return watch with
        {
            Workouts = workouts.Values.OrderBy(w => w.StartedAt).Select(w => w.ToWorkout()).ToList(),
            Sleep = sleep.Values.OrderBy(s => s.StartedAt).Select(s => s.ToSession()).ToList(),
        };
    }

    /// <summary>Reads back what <see cref="StoreAsync"/> stored. Null when there is nothing from this connection.</summary>
    internal static async Task<KnownWatchData?> LoadAsync(
        AppDbContext db, Guid accountId, DateTimeOffset connectedAt, CancellationToken cancellationToken)
    {
        var export = await db.WatchExports.AsNoTracking().SingleOrDefaultAsync(e => e.AccountId == accountId, cancellationToken);
        if (export?.ConnectedAt != connectedAt)
        {
            return null;
        }

        var months = await db.WatchMonths.AsNoTracking()
            .Where(m => m.AccountId == accountId)
            .OrderBy(m => m.Month)
            .Select(m => m.Samples)
            .ToListAsync(cancellationToken);
        var workouts = await db.Workouts.AsNoTracking().Where(w => w.AccountId == accountId).OrderBy(w => w.StartedAt).ToListAsync(cancellationToken);
        var sleep = await db.Sleep.AsNoTracking().Where(s => s.AccountId == accountId).OrderBy(s => s.StartedAt).ToListAsync(cancellationToken);

        List<ActivitySample> activity;
        try
        {
            activity = [.. months.SelectMany(PackedSamples.Unpack)];
        }
        catch (Exception ex) when (ex is IOException or FormatException or InvalidOperationException)
        {
            // Suunto still has it all.
            return null;
        }

        // Newer data may be there, so it is asked for as soon as somebody looks.
        return new KnownWatchData(
            export.ConnectedAt,
            export.FetchedAt,
            FreshUntil: DateTimeOffset.MinValue,
            new WatchData(
                activity,
                workouts.Select(w => w.ToWorkout()).ToList(),
                sleep.Select(s => s.ToSession()).ToList(),
                new BodyProfile(export.WeightKg, export.HeightCm, export.BirthDate, export.Gender)));
    }

    internal static async Task DeleteAsync(AppDbContext db, Guid accountId, CancellationToken cancellationToken)
    {
        await db.Sleep.Where(s => s.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await db.Workouts.Where(w => w.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await db.WatchMonths.Where(m => m.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await db.WatchExports.Where(e => e.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
    }

    private static async Task StoreSamplesAsync(
        AppDbContext db, Guid accountId, IReadOnlyList<ActivitySample> activity, CancellationToken cancellationToken)
    {
        var stored = await db.WatchMonths.Where(m => m.AccountId == accountId).ToDictionaryAsync(m => m.Month, cancellationToken);
        foreach (var month in activity.GroupBy(sample => new DateOnly(sample.Start.UtcDateTime.Year, sample.Start.UtcDateTime.Month, 1)))
        {
            var samples = PackedSamples.Pack(month.ToList());
            if (!stored.Remove(month.Key, out var known))
            {
                db.WatchMonths.Add(new WatchMonth { AccountId = accountId, Month = month.Key, Samples = samples });
            }
            else if (!known.Samples.AsSpan().SequenceEqual(samples))
            {
                known.Samples = samples;
            }
        }

        db.WatchMonths.RemoveRange(stored.Values);
    }

    private static async Task StoreExportAsync(
        AppDbContext db, Guid accountId, DateTimeOffset connectedAt, DateTimeOffset fetchedAt, BodyProfile profile, CancellationToken cancellationToken)
    {
        var export = await db.WatchExports.FindAsync([accountId], cancellationToken);
        if (export is null)
        {
            export = new WatchExport { AccountId = accountId, Gender = profile.Gender };
            db.WatchExports.Add(export);
        }

        (export.ConnectedAt, export.FetchedAt) = (connectedAt, fetchedAt);
        (export.WeightKg, export.HeightCm) = (profile.WeightKg, profile.HeightCm);
        (export.BirthDate, export.Gender) = (profile.BirthDate, profile.Gender);
    }
}
