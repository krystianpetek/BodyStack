using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Weights;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Weights;

/// <summary>An account's weights, at most one a day.</summary>
public sealed class WeightStore(AppDbContext db, AccountLocks locks)
{
    /// <returns>Oldest first. Days without a weight are left out.</returns>
    public async Task<IReadOnlyList<WeightRecord>> GetAsync(
        Guid accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => await db.Weights.AsNoTracking()
            .Where(w => w.AccountId == accountId && w.Date >= from && w.Date <= to)
            .OrderBy(w => w.Date)
            .ToListAsync(cancellationToken);

    /// <summary>Adds weights. A day that has one already gets the new one instead.</summary>
    public async Task SetAsync(
        Guid accountId, IReadOnlyDictionary<DateOnly, decimal> kilogramsByDate, CancellationToken cancellationToken)
    {
        using var _ = await locks.AcquireAsync(accountId, "weights", cancellationToken);

        var dates = kilogramsByDate.Keys.ToList();
        var stored = await db.Weights
            .Where(w => w.AccountId == accountId && dates.Contains(w.Date))
            .ToDictionaryAsync(w => w.Date, cancellationToken);

        foreach (var (date, kilograms) in kilogramsByDate)
        {
            if (stored.TryGetValue(date, out var weight))
            {
                weight.Kilograms = kilograms;
            }
            else
            {
                db.Weights.Add(new WeightRecord { AccountId = accountId, Date = date, Kilograms = kilograms });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public Task DeleteAsync(Guid accountId, DateOnly date, CancellationToken cancellationToken)
        => db.Weights.Where(w => w.AccountId == accountId && w.Date == date).ExecuteDeleteAsync(cancellationToken);
}
