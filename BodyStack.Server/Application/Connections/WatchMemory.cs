using BodyStack.Server.Domain.Watch;
using Microsoft.Extensions.Options;

namespace BodyStack.Server.Application.Connections;

/// <param name="ConnectedAt">The connection it came through. It must not be shown after connecting again.</param>
/// <param name="FetchedAt">What the watch sent later is not in it.</param>
public sealed record KnownWatchData(DateTimeOffset ConnectedAt, DateTimeOffset FetchedAt, DateTimeOffset FreshUntil, WatchData Data)
{
    /// <summary>For when nobody knows whether there is anything newer.</summary>
    public WatchData AsOfFetch() => Data with { KnownUntil = FetchedAt };
}

/// <summary>
/// The last watch data of each account, ready to be used. The same data is in the database (ADR 0009), so whatever is not
/// here is read from there. When all of it together takes too much memory, the accounts that were away the longest lose
/// theirs.
/// </summary>
public sealed class WatchMemory(IOptions<FetchOptions> options)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Kept> _kept = [];
    private readonly HashSet<Guid> _visited = [];
    private long _uses;

    private sealed record Kept(KnownWatchData Known, long Bytes)
    {
        public long LastUse { get; set; }
    }

    public KnownWatchData? Find(Guid accountId)
    {
        lock (_lock)
        {
            if (!_kept.TryGetValue(accountId, out var kept))
            {
                return null;
            }

            kept.LastUse = ++_uses;
            return kept.Known;
        }
    }

    public void Keep(Guid accountId, KnownWatchData known)
    {
        lock (_lock)
        {
            _kept[accountId] = new Kept(known, EstimateBytes(known.Data)) { LastUse = ++_uses };

            // The newest one always stays. Without it the account would read everything again for every page.
            while (_kept.Count > 1 && _kept.Values.Sum(kept => kept.Bytes) > options.Value.WatchMemoryMegabytes * 1024L * 1024L)
            {
                _kept.Remove(_kept.MinBy(kept => kept.Value.LastUse).Key);
            }
        }
    }

    public void Remove(Guid accountId)
    {
        lock (_lock)
        {
            _kept.Remove(accountId);
        }
    }

    /// <summary>True once for each account since the server started.</summary>
    public bool IsFirstVisit(Guid accountId)
    {
        lock (_lock)
        {
            return _visited.Add(accountId);
        }
    }

    /// <summary>Rounded up from what the records take in memory. The samples make up nearly all of it.</summary>
    public static long EstimateBytes(WatchData data)
        => (data.Activity.Count * 40L) + (data.Workouts.Count * 1000L) + (data.Sleep.Count * 250L);
}
