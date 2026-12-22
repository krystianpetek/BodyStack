using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Integrations.Demo;
using Microsoft.Extensions.Caching.Memory;

namespace BodyStack.Server.Application.Connections;

/// <summary>An account's Suunto connection and the watch data drawn from it.</summary>
/// <remarks>
/// Suunto can only export the whole history at once, so it is kept in memory for a while. Nothing is written to disk.
/// </remarks>
public sealed class SuuntoWatch(
    ConnectionStore connections,
    IServiceClientFactory clients,
    AccountLocks locks,
    IMemoryCache cache,
    TimeProvider clock)
{
    private const ConnectionService Service = ConnectionService.Suunto;
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(15);

    private sealed record CacheKey(Guid AccountId);

    private sealed record CacheEntry(DateTimeOffset ConnectedAt, DateTimeOffset FreshUntil, WatchData Data);

    public async Task ConnectAsync(Account account, string token, CancellationToken cancellationToken)
    {
        try
        {
            await clients.CreateSuuntoClient(account).GetProfileAsync(token, cancellationToken);
        }
        catch (ServiceUnauthorizedException)
        {
            throw new ConnectionRejectedException(Service);
        }

        await connections.SaveAsync(account.Id, Service, externalUserId: null, token, refreshToken: null, cancellationToken);
    }

    public async Task DisconnectAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await connections.RemoveAsync(accountId, Service, cancellationToken);
        Forget(accountId);
    }

    /// <summary>Makes the next read fetch fresh data.</summary>
    public void Forget(Guid accountId) => cache.Remove(new CacheKey(accountId));

    /// <exception cref="ConnectionUnavailableException">The connection is missing or expired.</exception>
    public async Task<WatchData> GetDataAsync(Account account, CancellationToken cancellationToken)
    {
        using var _ = await locks.AcquireAsync(account.Id, "suunto", cancellationToken);

        var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
        var key = new CacheKey(account.Id);
        var now = clock.GetUtcNow();

        // Data fetched through an earlier connection must not survive reconnecting.
        if (cache.TryGetValue(key, out CacheEntry? cached)
            && cached!.ConnectedAt == credentials.ConnectedAt
            && now < cached.FreshUntil)
        {
            return cached.Data;
        }

        try
        {
            var client = clients.CreateSuuntoClient(account);
            var activity = client.GetActivityAsync(credentials.Token, cancellationToken);
            var workouts = client.GetWorkoutsAsync(credentials.Token, cancellationToken);
            var sleep = client.GetSleepAsync(credentials.Token, cancellationToken);
            var profile = client.GetProfileAsync(credentials.Token, cancellationToken);
            await Task.WhenAll(activity, workouts, sleep, profile);

            var data = new WatchData(await activity, await workouts, await sleep, await profile);

            // The demo costs nothing to ask again, so its current day always reaches up to now.
            var freshUntil = account.IsDemo ? DemoStory.NextSampleAfter(now) : now + CacheTime;
            cache.Set(key, new CacheEntry(credentials.ConnectedAt, freshUntil, data), freshUntil - now);
            return data;
        }
        catch (ServiceUnauthorizedException)
        {
            await connections.MarkExpiredAsync(account.Id, Service, credentials.ConnectedAt, CancellationToken.None);
            throw new ConnectionUnavailableException(Service, ConnectionStatus.Expired);
        }
    }

    /// <returns>Null when the connection is missing or expired.</returns>
    public async Task<WatchData?> TryGetDataAsync(Account account, CancellationToken cancellationToken)
    {
        try
        {
            return await GetDataAsync(account, cancellationToken);
        }
        catch (ConnectionUnavailableException)
        {
            return null;
        }
    }
}
