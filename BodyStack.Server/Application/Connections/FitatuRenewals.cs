using System.Collections.Concurrent;
using BodyStack.Server.Security;

namespace BodyStack.Server.Application.Connections;

/// <summary>Decides when a Fitatu token is worth renewing before it ends. Lost in a restart, which does no harm.</summary>
public sealed class FitatuRenewals(TimeProvider clock)
{
    private static readonly TimeSpan BeforeEnd = TimeSpan.FromMinutes(5);

    /// <summary>A service that gives very short tokens, or has another idea of the time, is not asked with every request.</summary>
    private static readonly TimeSpan ShortestPause = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _last = new();

    public bool IsDue(Guid accountId, string token)
    {
        var now = clock.GetUtcNow();
        return JwtParser.FindLifetime(token)?.Until is { } until
            && now >= until - BeforeEnd
            && !(_last.TryGetValue(accountId, out var last) && now - last < ShortestPause);
    }

    public void Remember(Guid accountId) => _last[accountId] = clock.GetUtcNow();
}
