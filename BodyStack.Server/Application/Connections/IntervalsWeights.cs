using System.Collections.Concurrent;
using BodyStack.Server.Application.Weights;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Application.Connections;

/// <summary>When intervals.icu may be asked again, by account. Lost in a restart, which does no harm.</summary>
public sealed class IntervalsPauses
{
    private readonly ConcurrentDictionary<Guid, Pause> _pauses = new();

    /// <param name="IsRequired">intervals.icu itself asked to wait. Otherwise a person may try again sooner.</param>
    public sealed record Pause(DateTimeOffset Until, bool IsRequired);

    public Pause? Get(Guid accountId) => _pauses.GetValueOrDefault(accountId);

    public void Set(Guid accountId, Pause pause) => _pauses[accountId] = pause;

    public void Clear(Guid accountId) => _pauses.TryRemove(accountId, out _);
}

/// <summary>An account's intervals.icu connection and the weights drawn from it. Nothing else is read, and nothing is written there.</summary>
public sealed class IntervalsWeights(
    ConnectionStore connections,
    WeightStore weights,
    IServiceClientFactory clients,
    AccountLocks locks,
    IntervalsPauses pauses,
    BackgroundFetches fetches,
    TimeProvider clock)
{
    private const ConnectionService Service = ConnectionService.Intervals;

    /// <summary>The whole history. Nothing in the app is older.</summary>
    private static readonly DateOnly FirstDay = new(2000, 1, 1);

    /// <summary>Weights this recent may still be added or corrected in intervals.icu.</summary>
    private const int RecentDays = 30;

    private static readonly TimeSpan RefreshEvery = TimeSpan.FromHours(1);

    /// <summary>Pressing the button again right away does not ask again.</summary>
    private static readonly TimeSpan ShortestPause = TimeSpan.FromSeconds(30);

    /// <summary>After a failure, opening the page does not wait for the service each time.</summary>
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromMinutes(5);

    /// <summary>Checks the key by fetching the whole history of weights with it.</summary>
    public async Task ConnectAsync(Account account, string apiKey, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(account.Id, cancellationToken);
        var today = Today(account);
        IReadOnlyDictionary<DateOnly, decimal> history;
        try
        {
            history = await clients.CreateIntervalsClient(account).GetWeightsAsync(apiKey, FirstDay, today, cancellationToken);
        }
        catch (ServiceUnauthorizedException)
        {
            throw new ConnectionRejectedException(Service);
        }

        await connections.SaveAsync(account.Id, Service, externalUserId: null, apiKey, refreshToken: null, cancellationToken);

        // Everything is replaced, so weights of another intervals.icu account cannot stay behind.
        await StoreAsync(account, FirstDay, today, history, cancellationToken);
    }

    /// <summary>Removes the connection and the weights drawn from it. The person's own weights stay.</summary>
    public async Task DisconnectAsync(Guid accountId, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);
        await connections.RemoveAsync(accountId, Service, cancellationToken);
        await weights.DeleteImportedAsync(accountId, cancellationToken);
        pauses.Clear(accountId);
    }

    /// <summary>Fetches recent weights when somebody asks for it.</summary>
    /// <exception cref="ConnectionUnavailableException">The connection is missing or expired.</exception>
    public async Task RefreshAsync(Account account, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(account.Id, cancellationToken);
        var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
        if (clock.GetUtcNow() - credentials.FetchedAt >= ShortestPause || credentials.FetchedAt is null)
        {
            await FetchAsync(account, credentials, cancellationToken);
        }
    }

    /// <summary>
    /// Starts fetching recent weights when the last time was long ago, and does not wait. A failure is kept quiet: the
    /// stored weights are still true.
    /// </summary>
    public async Task<UpdateState> StartRefreshWhenDueAsync(Account account, CancellationToken cancellationToken)
    {
        // The demo's weights are stored before anybody asks for them.
        if (account.IsDemo)
        {
            return UpdateState.Done;
        }

        try
        {
            var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
            var key = new FetchKey(account.Id, DataSource.Weight, credentials.ConnectedAt);
            var state = fetches.GetState(key);
            if (state == UpdateState.Done && IsDue(account.Id, credentials))
            {
                _ = fetches.Start(key, async (services, stopping) =>
                {
                    await services.GetRequiredService<IntervalsWeights>().RefreshWhenDueAsync(account, stopping);
                    return true;
                });
                return UpdateState.Checking;
            }

            return state;
        }
        catch (ConnectionUnavailableException)
        {
            return UpdateState.Done;
        }
    }

    private async Task RefreshWhenDueAsync(Account account, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(account.Id, cancellationToken);
        try
        {
            var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
            if (IsDue(account.Id, credentials))
            {
                await FetchAsync(account, credentials, cancellationToken);
            }
        }
        catch (DomainException)
        {
            // The connection's status and the time of the last fetch tell the person.
        }
    }

    private bool IsDue(Guid accountId, ConnectionCredentials credentials)
    {
        var now = clock.GetUtcNow();
        return (credentials.FetchedAt is null || now - credentials.FetchedAt >= RefreshEvery) && !(now < pauses.Get(accountId)?.Until);
    }

    /// <summary>Everything the story of the demo has weighed since a day.</summary>
    public async Task FetchForDemoAsync(Account demo, DateOnly from, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(demo.Id, cancellationToken);
        var today = Today(demo);
        await StoreAsync(demo, from, today, await clients.CreateIntervalsClient(demo).GetWeightsAsync("demo", from, today, cancellationToken), cancellationToken);
    }

    private async Task FetchAsync(Account account, ConnectionCredentials credentials, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (pauses.Get(account.Id) is { IsRequired: true } pause && now < pause.Until)
        {
            throw new LimitReachedException("service_busy", pause.Until - now);
        }

        var today = Today(account);
        var from = credentials.FetchedAt is { } last
            ? DayCalendar.DateOf(last, account.GetTimeZone()).AddDays(-RecentDays)
            : FirstDay;
        try
        {
            var recent = await clients.CreateIntervalsClient(account).GetWeightsAsync(credentials.Token, from, today, cancellationToken);
            await StoreAsync(account, from, today, recent, cancellationToken);
        }
        catch (ServiceUnauthorizedException)
        {
            await connections.MarkExpiredAsync(account.Id, Service, credentials.ConnectedAt, CancellationToken.None);
            throw new ConnectionUnavailableException(Service, ConnectionStatus.Expired);
        }
        catch (LimitReachedException limit)
        {
            pauses.Set(account.Id, new(now + limit.RetryAfter, IsRequired: true));
            throw;
        }
        catch (ServiceUnavailableException)
        {
            pauses.Set(account.Id, new(now + PauseAfterFailure, IsRequired: false));
            throw;
        }
    }

    private async Task StoreAsync(
        Account account, DateOnly from, DateOnly today, IReadOnlyDictionary<DateOnly, decimal> fetched, CancellationToken cancellationToken)
    {
        await weights.ReplaceImportedAsync(
            account.Id, from, fetched.Where(w => w.Key >= from && w.Key <= today).ToDictionary(), cancellationToken);
        await connections.SetFetchedAsync(account.Id, Service, cancellationToken);
        pauses.Clear(account.Id);
    }

    private DateOnly Today(Account account) => DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());

    /// <summary>One at a time, so that two open pages ask once, and nothing is stored after disconnecting.</summary>
    private Task<IDisposable> LockAsync(Guid accountId, CancellationToken cancellationToken)
        => locks.AcquireAsync(accountId, "intervals", cancellationToken);
}
