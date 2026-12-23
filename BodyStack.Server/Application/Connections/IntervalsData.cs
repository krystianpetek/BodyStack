using System.Collections.Concurrent;
using BodyStack.Server.Application.Weights;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Intervals;
using BodyStack.Server.Integrations.Intervals;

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

/// <summary>
/// What is stored from intervals.icu for some days, to be used where Fitatu or Suunto has nothing (ADR 0008).
/// </summary>
/// <param name="DaysFetchedAt">When the days were last asked for. Null when they never were.</param>
/// <param name="State">Whether anything newer is on its way.</param>
public sealed record IntervalsReading(
    IReadOnlyDictionary<DateOnly, IntervalsDay> Days,
    IReadOnlyList<IntervalsWorkout> Workouts,
    DateTimeOffset? DaysFetchedAt,
    UpdateState State)
{
    public static readonly IntervalsReading None = new(new Dictionary<DateOnly, IntervalsDay>(), [], null, UpdateState.Done);
}

/// <summary>An account's intervals.icu connection and everything drawn from it. Nothing is ever written there.</summary>
public sealed class IntervalsData(
    ConnectionStore connections,
    WeightStore weights,
    IntervalsHistory history,
    IServiceClientFactory clients,
    AccountLocks locks,
    IntervalsPauses pauses,
    BackgroundFetches fetches,
    TimeProvider clock,
    ILogger<IntervalsData> logger)
{
    /// <summary>Held by whoever changes what is stored from intervals.icu.</summary>
    public const string LockName = "intervals";

    private const ConnectionService Service = ConnectionService.Intervals;

    /// <summary>The whole history. Nothing in the app is older.</summary>
    private static readonly DateOnly FirstDay = new(2000, 1, 1);

    /// <summary>What is this recent may still be added or corrected in intervals.icu.</summary>
    private const int RecentDays = 30;

    /// <summary>Nobody plans fuel for a race that is further away.</summary>
    private const int DaysAhead = 2 * 365;

    private static readonly TimeSpan RefreshEvery = TimeSpan.FromHours(1);

    /// <summary>Pressing the button again right away does not ask again.</summary>
    private static readonly TimeSpan ShortestPause = TimeSpan.FromSeconds(30);

    /// <summary>After a failure, opening the page does not wait for the service each time.</summary>
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Checks the key by fetching the whole history of days with it. The rest follows in the background, so that nobody
    /// waits for it.
    /// </summary>
    public async Task ConnectAsync(Account account, string apiKey, CancellationToken cancellationToken)
    {
        using (await LockAsync(account.Id, cancellationToken))
        {
            var now = clock.GetUtcNow();
            var today = Today(account);
            IReadOnlyList<IntervalsWellness> days;
            try
            {
                days = await clients.CreateIntervalsClient(account).GetWellnessAsync(apiKey, FirstDay, today, cancellationToken);
            }
            catch (ServiceUnauthorizedException)
            {
                throw new ConnectionRejectedException(Service);
            }

            await connections.SaveAsync(account.Id, Service, externalUserId: null, apiKey, refreshToken: null, cancellationToken);

            // Everything is fetched from the start and replaced, so nothing of another intervals.icu account can stay behind.
            await history.ForgetFetchTimesAsync(account.Id, cancellationToken);
            await StoreDaysAsync(account, FirstDay, today, days, now, cancellationToken);
        }

        await StartRefreshWhenDueAsync(account, cancellationToken);
    }

    /// <summary>Removes the connection and everything drawn from it. The person's own weights and races stay.</summary>
    public async Task DisconnectAsync(Guid accountId, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);
        await connections.RemoveAsync(accountId, Service, cancellationToken);
        await weights.DeleteImportedAsync(accountId, cancellationToken);
        await history.DeleteAsync(accountId, cancellationToken);
        pauses.Clear(accountId);
    }

    /// <summary>Fetches what is recent when somebody asks for it.</summary>
    /// <exception cref="ConnectionUnavailableException">The connection is missing or expired.</exception>
    public async Task RefreshAsync(Account account, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(account.Id, cancellationToken);
        var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
        if (clock.GetUtcNow() - credentials.FetchedAt >= ShortestPause || credentials.FetchedAt is null)
        {
            await FetchAsync(account, credentials, Enum.GetValues<IntervalsKind>(), cancellationToken);
        }
    }

    /// <summary>Reads what is stored for some days without waiting, and starts fetching anything newer.</summary>
    public async Task<IntervalsReading> ReadAsync(Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        // Asked before reading, so that a fetch ending in between is not taken for one that never ran.
        var state = await StartRefreshWhenDueAsync(account, cancellationToken);
        var times = await history.GetFetchTimesAsync(account.Id, cancellationToken);
        return new IntervalsReading(
            await history.GetDaysAsync(account.Id, from, to, cancellationToken),
            await history.GetWorkoutsAsync(account.Id, from, to, cancellationToken),
            times.TryGetValue(IntervalsKind.Days, out var fetchedAt) ? fetchedAt : null,
            state);
    }

    /// <summary>
    /// Starts fetching what is recent when the last time was long ago, and does not wait. A failure is kept quiet: what
    /// is stored is still true.
    /// </summary>
    public async Task<UpdateState> StartRefreshWhenDueAsync(Account account, CancellationToken cancellationToken)
    {
        // The demo's data is stored before anybody asks for them.
        if (account.IsDemo)
        {
            return UpdateState.Done;
        }

        try
        {
            var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
            var key = new FetchKey(account.Id, DataSource.Intervals, credentials.ConnectedAt);
            var state = fetches.GetState(key);
            if (state == UpdateState.Done && (await FindDueAsync(account.Id, cancellationToken)).Count > 0)
            {
                _ = fetches.Start(key, async (services, stopping) =>
                {
                    await services.GetRequiredService<IntervalsData>().RefreshWhenDueAsync(account, stopping);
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
            if (await FindDueAsync(account.Id, cancellationToken) is { Count: > 0 } due)
            {
                await FetchAsync(account, credentials, due, cancellationToken);
            }
        }
        catch (DomainException)
        {
            // The connection's status and the time of the last fetch tell the person.
        }
    }

    /// <summary>The kinds that were never fetched, or last a while ago. None while intervals.icu is to be left alone.</summary>
    private async Task<IReadOnlyList<IntervalsKind>> FindDueAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (now < pauses.Get(accountId)?.Until)
        {
            return [];
        }

        var times = await history.GetFetchTimesAsync(accountId, cancellationToken);
        return Enum.GetValues<IntervalsKind>()
            .Where(kind => !times.TryGetValue(kind, out var fetchedAt) || now - fetchedAt >= RefreshEvery)
            .ToList();
    }

    /// <summary>Everything the story of the demo has weighed since a day.</summary>
    public async Task FetchForDemoAsync(Account demo, DateOnly from, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(demo.Id, cancellationToken);
        var today = Today(demo);
        var days = await clients.CreateIntervalsClient(demo).GetWellnessAsync("demo", from, today, cancellationToken);
        await StoreDaysAsync(demo, from, today, days, clock.GetUtcNow(), cancellationToken);
    }

    private async Task FetchAsync(
        Account account, ConnectionCredentials credentials, IReadOnlyCollection<IntervalsKind> kinds, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (pauses.Get(account.Id) is { IsRequired: true } pause && now < pause.Until)
        {
            throw new LimitReachedException("service_busy", pause.Until - now);
        }

        var client = clients.CreateIntervalsClient(account);
        var today = Today(account);
        var times = await history.GetFetchTimesAsync(account.Id, cancellationToken);

        if (kinds.Contains(IntervalsKind.Days))
        {
            var from = FromOf(IntervalsKind.Days);
            try
            {
                var days = await client.GetWellnessAsync(credentials.Token, from, today, cancellationToken);
                await StoreDaysAsync(account, from, today, days, now, cancellationToken);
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

        // The weights and the days are safe by now. Trouble with the rest must not look like trouble with them.
        var mayGoOn = await TryAsync(IntervalsKind.Workouts, async () =>
        {
            // Tomorrow is asked for as well, because today alone could mean only its first moment.
            var from = FromOf(IntervalsKind.Workouts);
            var workouts = await client.GetWorkoutsAsync(credentials.Token, from, today.AddDays(1), cancellationToken);
            await history.StoreWorkoutsAsync(account, from, workouts, now, cancellationToken);
        });
        if (mayGoOn)
        {
            await TryAsync(IntervalsKind.Races, async () =>
            {
                var races = await client.GetRacesAsync(credentials.Token, today, today.AddDays(DaysAhead), cancellationToken);
                await history.StoreRacesAsync(account.Id, today, races, now, cancellationToken);
            });
        }

        async Task<bool> TryAsync(IntervalsKind kind, Func<Task> fetch)
        {
            try
            {
                if (kinds.Contains(kind))
                {
                    await fetch();
                }
            }
            catch (LimitReachedException limit)
            {
                pauses.Set(account.Id, new(now + limit.RetryAfter, IsRequired: true));
                return false;
            }
            catch (Exception ex) when (ex is ServiceUnavailableException or ServiceUnauthorizedException)
            {
                // The key works for the days, so a refusal here is not about the key.
                logger.LogWarning(ex, "Fetching {Kind} from intervals.icu failed", kind);
                pauses.Set(account.Id, new(now + PauseAfterFailure, IsRequired: false));
            }

            return true;
        }

        DateOnly FromOf(IntervalsKind kind)
            => times.TryGetValue(kind, out var last) ? DayCalendar.DateOf(last, account.GetTimeZone()).AddDays(-RecentDays) : FirstDay;
    }

    private async Task StoreDaysAsync(
        Account account,
        DateOnly from,
        DateOnly today,
        IReadOnlyList<IntervalsWellness> fetched,
        DateTimeOffset askedAt,
        CancellationToken cancellationToken)
    {
        var days = fetched.Where(day => day.Day.Date >= from && day.Day.Date <= today).ToList();
        await weights.ReplaceImportedAsync(
            account.Id,
            from,
            days.Where(day => day.Kilograms is not null).ToDictionary(day => day.Day.Date, day => day.Kilograms!.Value),
            cancellationToken);
        await history.StoreDaysAsync(account.Id, from, days.Select(day => day.Day), askedAt, cancellationToken);
        await connections.SetFetchedAsync(account.Id, Service, cancellationToken);
        pauses.Clear(account.Id);
    }

    private DateOnly Today(Account account) => DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());

    /// <summary>One at a time, so that two open pages ask once, and nothing is stored after disconnecting.</summary>
    private Task<IDisposable> LockAsync(Guid accountId, CancellationToken cancellationToken)
        => locks.AcquireAsync(accountId, LockName, cancellationToken);
}
