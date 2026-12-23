using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Connections;

internal static class StoredRecords
{
    /// <summary>
    /// Makes the stored records the same as the current ones. Almost all of them are there already, so only the
    /// differences are written. Whoever calls it saves the changes.
    /// </summary>
    public static async Task ReplaceAsync<TRecord, TKey>(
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

    /// <summary>Saves, and lets go of the records. Years of them would otherwise slow down whatever else is saved.</summary>
    public static async Task SaveAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }
}
