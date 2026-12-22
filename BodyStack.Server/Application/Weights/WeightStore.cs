using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Weights;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Weights;

/// <summary>An account's weights, at most one a day for whoever reads them.</summary>
public sealed class WeightStore(AppDbContext db, AccountLocks locks)
{
    /// <returns>Oldest first. Days without a weight are left out. A weight of the person's own wins over an imported one.</returns>
    public async Task<IReadOnlyList<WeightRecord>> GetAsync(
        Guid accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var stored = await db.Weights.AsNoTracking()
            .Where(w => w.AccountId == accountId && w.Date >= from && w.Date <= to)
            .ToListAsync(cancellationToken);
        return stored.GroupBy(w => w.Date).Select(day => day.MinBy(w => w.Source)!).OrderBy(w => w.Date).ToList();
    }

    /// <summary>Stores weights of the person's own. A day that has one already gets the new one instead.</summary>
    /// <param name="source">By hand or from a file.</param>
    public async Task SetOwnAsync(
        Guid accountId, IReadOnlyDictionary<DateOnly, decimal> kilogramsByDate, WeightSource source, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);

        var dates = kilogramsByDate.Keys.ToList();
        var stored = await db.Weights
            .Where(w => w.AccountId == accountId && w.Source != WeightSource.Intervals && dates.Contains(w.Date))
            .ToListAsync(cancellationToken);
        await ReplaceAsync(accountId, stored, kilogramsByDate, source, cancellationToken);
    }

    /// <summary>Deletes the person's own weight. One from intervals.icu stays, because it would only come back.</summary>
    public async Task DeleteOwnAsync(Guid accountId, DateOnly date, CancellationToken cancellationToken)
        => await db.Weights
            .Where(w => w.AccountId == accountId && w.Date == date && w.Source != WeightSource.Intervals)
            .ExecuteDeleteAsync(cancellationToken);

    /// <summary>How many of the days have a weight of the person's own.</summary>
    public Task<int> CountOwnAsync(Guid accountId, IReadOnlyCollection<DateOnly> dates, CancellationToken cancellationToken)
        => db.Weights.CountAsync(
            w => w.AccountId == accountId && w.Source != WeightSource.Intervals && dates.Contains(w.Date), cancellationToken);

    /// <summary>
    /// Makes the imported weights from a day on the same as in intervals.icu, so what was corrected or deleted there is
    /// corrected or deleted here.
    /// </summary>
    public async Task ReplaceImportedAsync(
        Guid accountId, DateOnly from, IReadOnlyDictionary<DateOnly, decimal> kilogramsByDate, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);
        var stored = await db.Weights
            .Where(w => w.AccountId == accountId && w.Source == WeightSource.Intervals && w.Date >= from)
            .ToListAsync(cancellationToken);
        await ReplaceAsync(accountId, stored, kilogramsByDate, WeightSource.Intervals, cancellationToken);
    }

    public async Task DeleteImportedAsync(Guid accountId, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);
        await db.Weights
            .Where(w => w.AccountId == accountId && w.Source == WeightSource.Intervals)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task ReplaceAsync(
        Guid accountId,
        IReadOnlyList<WeightRecord> stored,
        IReadOnlyDictionary<DateOnly, decimal> kilogramsByDate,
        WeightSource source,
        CancellationToken cancellationToken)
    {
        var kept = new HashSet<DateOnly>();
        foreach (var weight in stored)
        {
            if (weight.Source == source && kilogramsByDate.TryGetValue(weight.Date, out var kilograms))
            {
                weight.Kilograms = kilograms;
                kept.Add(weight.Date);
            }
            else
            {
                db.Weights.Remove(weight);
            }
        }

        db.Weights.AddRange(kilogramsByDate
            .Where(w => !kept.Contains(w.Key))
            .Select(w => new WeightRecord { AccountId = accountId, Date = w.Key, Source = source, Kilograms = w.Value }));
        await db.SaveChangesAsync(cancellationToken);
    }

    private Task<IDisposable> LockAsync(Guid accountId, CancellationToken cancellationToken)
        => locks.AcquireAsync(accountId, "weights", cancellationToken);
}
