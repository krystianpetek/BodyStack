using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Integrations;
using BodyStack.Server.Integrations.Demo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BodyStack.Server.Application.Connections;

/// <param name="Data">Null when the connection is missing or expired, or when nothing has come since the server started.</param>
public sealed record WatchReading(WatchData? Data, UpdateState State);

/// <summary>An account's Suunto connection and the watch data drawn from it.</summary>
/// <remarks>
/// Suunto can only export the whole history at once, so it is kept in memory, and shown while a newer one is on its way.
/// Nights and workouts are also stored each time, see <see cref="WatchHistory"/>. Positions and routes are never read.
/// </remarks>
public sealed class SuuntoWatch(
    AppDbContext db,
    ConnectionStore connections,
    IServiceClientFactory clients,
    AccountLocks locks,
    BackgroundFetches fetches,
    IOptions<FetchOptions> options,
    WatchMemory memory,
    TimeProvider clock)
{
    private const ConnectionService Service = ConnectionService.Suunto;

    /// <summary>Within this time the watch data counts as up to date.</summary>
    private static readonly TimeSpan FreshFor = TimeSpan.FromMinutes(15);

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

    /// <summary>Removes the connection, and the nights and workouts drawn from it. Reconnecting brings them back.</summary>
    public async Task DisconnectAsync(Guid accountId, CancellationToken cancellationToken)
    {
        using var _ = await LockStoredAsync(accountId, cancellationToken);
        await connections.RemoveAsync(accountId, Service, cancellationToken);
        memory.Remove(accountId);
        await db.Sleep.Where(s => s.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await db.Workouts.Where(w => w.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>Makes the next read fetch newer data. What is known stays until it comes.</summary>
    public void Forget(Guid accountId)
    {
        if (memory.Find(accountId) is { } known)
        {
            memory.Keep(accountId, known with { FreshUntil = DateTimeOffset.MinValue });
        }
    }

    /// <summary>Reads what is known without waiting for Suunto, and starts fetching anything newer.</summary>
    public async Task<WatchReading> ReadAsync(Account account, CancellationToken cancellationToken)
    {
        // The demo's watch answers at once.
        if (account.IsDemo)
        {
            return new WatchReading(await TryGetDataAsync(account, cancellationToken), UpdateState.Done);
        }

        try
        {
            var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);

            // Asked before looking, so that a fetch ending in between is not started again.
            var state = fetches.GetState(KeyOf(account, credentials));
            var known = Find(account, credentials);
            if (IsFresh(known))
            {
                return new WatchReading(known!.Data, UpdateState.Done);
            }

            if (state != UpdateState.Failed)
            {
                _ = StartFetch(account, credentials);
                state = UpdateState.Checking;
            }

            return new WatchReading(known is null ? null : known.Data with { KnownUntil = known.FetchedAt }, state);
        }
        catch (ConnectionUnavailableException)
        {
            return new WatchReading(null, UpdateState.Done);
        }
    }

    /// <summary>For pages that make no sense without watch data. Waits for Suunto only when nothing at all is known.</summary>
    /// <exception cref="ServiceUnavailableException">Nothing is known, and Suunto does not answer.</exception>
    public async Task<WatchReading> ReadOrWaitAsync(Account account, CancellationToken cancellationToken)
    {
        var reading = await ReadAsync(account, cancellationToken);
        return reading switch
        {
            { Data: null, State: UpdateState.Failed } => throw new ServiceUnavailableException(Service),
            { Data: null, State: UpdateState.Checking } => new WatchReading(await TryGetDataAsync(account, cancellationToken), UpdateState.Done),
            _ => reading,
        };
    }

    /// <summary>Waits for Suunto unless the watch data is up to date. For work in the background, and for files.</summary>
    /// <returns>Null when the connection is missing or expired.</returns>
    public async Task<WatchData?> TryGetDataAsync(Account account, CancellationToken cancellationToken)
    {
        try
        {
            var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
            var known = Find(account, credentials);
            return IsFresh(known) ? known!.Data : await StartFetch(account, credentials).WaitAsync(cancellationToken);
        }
        catch (ConnectionUnavailableException)
        {
            return null;
        }
    }

    private static FetchKey KeyOf(Account account, ConnectionCredentials credentials)
        => new(account.Id, DataSource.Watch, credentials.ConnectedAt);

    /// <summary>Data fetched through an earlier connection must not survive reconnecting.</summary>
    private KnownWatchData? Find(Account account, ConnectionCredentials credentials)
        => memory.Find(account.Id) is { } known && known.ConnectedAt == credentials.ConnectedAt ? known : null;

    private bool IsFresh(KnownWatchData? known) => known is not null && clock.GetUtcNow() < known.FreshUntil;

    private Task<WatchData> StartFetch(Account account, ConnectionCredentials credentials)
        => fetches.Start(
            KeyOf(account, credentials),
            (services, stopping) => services.GetRequiredService<SuuntoWatch>().FetchAsync(account, credentials, stopping));

    private async Task<WatchData> FetchAsync(Account account, ConnectionCredentials credentials, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        try
        {
            var data = await ServiceCall.WithinAsync(
                Service, options.Value.WatchLimit, limited => ExportAsync(account, credentials.Token, limited), cancellationToken);

            // The demo costs nothing to ask again, so its current day always reaches up to now.
            var freshUntil = account.IsDemo ? DemoStory.NextSampleAfter(now) : clock.GetUtcNow() + FreshFor;
            await KeepAsync(account, new KnownWatchData(credentials.ConnectedAt, now, freshUntil, data), cancellationToken);
            return data;
        }
        catch (ServiceUnauthorizedException)
        {
            await connections.MarkExpiredAsync(account.Id, Service, credentials.ConnectedAt, CancellationToken.None);
            throw new ConnectionUnavailableException(Service, ConnectionStatus.Expired);
        }
    }

    private async Task<WatchData> ExportAsync(Account account, string token, CancellationToken cancellationToken)
    {
        var client = clients.CreateSuuntoClient(account);
        var activity = client.GetActivityAsync(token, cancellationToken);
        var workouts = client.GetWorkoutsAsync(token, cancellationToken);
        var sleep = client.GetSleepAsync(token, cancellationToken);
        var profile = client.GetProfileAsync(token, cancellationToken);
        await Task.WhenAll(activity, workouts, sleep, profile);
        return new WatchData(await activity, await workouts, await sleep, await profile);
    }

    private async Task KeepAsync(Account account, KnownWatchData fetched, CancellationToken cancellationToken)
    {
        using var _ = await LockStoredAsync(account.Id, cancellationToken);

        // The person may have disconnected, or used another token, while the data was being fetched.
        var current = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
        if (current.ConnectedAt != fetched.ConnectedAt)
        {
            throw new ConnectionUnavailableException(Service, ConnectionStatus.Disconnected);
        }

        await WatchHistory.StoreAsync(db, account, fetched.Data, cancellationToken);
        memory.Keep(account.Id, fetched);
    }

    /// <summary>Only for storing, so that disconnecting never waits for Suunto.</summary>
    private Task<IDisposable> LockStoredAsync(Guid accountId, CancellationToken cancellationToken)
        => locks.AcquireAsync(accountId, "suunto-stored", cancellationToken);
}
