using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Integrations;
using BodyStack.Server.Integrations.Fitatu;
using BodyStack.Server.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BodyStack.Server.Application.Connections;

/// <param name="Meals">Null when they were never fetched.</param>
/// <param name="IsFinal">Fetched after the day had ended.</param>
/// <param name="CannotAnswer">
/// There is no food, and Fitatu cannot say whether there should be: it is not connected, its connection has expired, or
/// its last answer was a failure. Then intervals.icu may stand in for it (ADR 0008).
/// </param>
public sealed record MealsReading(IReadOnlyList<Meal>? Meals, UpdateState State, bool IsFinal, bool CannotAnswer = false);

/// <summary>An account's Fitatu connection and the meals drawn from it.</summary>
public sealed class FitatuMeals(
    AppDbContext db,
    ConnectionStore connections,
    IServiceClientFactory clients,
    AccountLocks locks,
    BackgroundFetches fetches,
    FitatuRenewals renewals,
    IOptions<FetchOptions> options,
    TimeProvider clock,
    ILogger<FitatuMeals> logger)
{
    private const ConnectionService Service = ConnectionService.Fitatu;

    /// <summary>Opening the same day again this soon does not ask Fitatu again.</summary>
    private static readonly TimeSpan FreshFor = TimeSpan.FromSeconds(30);

    /// <summary>The same for a day that was fetched after it had ended, once this many days have passed.</summary>
    private static readonly TimeSpan OldDayFreshFor = TimeSpan.FromDays(1);

    /// <summary>People still add what they forgot to the last few days.</summary>
    private const int DaysStillFilledIn = 7;

    public async Task ConnectAsync(Account account, string username, string password, CancellationToken cancellationToken)
    {
        FitatuLogin login;
        try
        {
            login = await clients.CreateFitatuClient(account).LoginAsync(username, password, cancellationToken);
        }
        catch (ServiceUnauthorizedException)
        {
            throw new ConnectionRejectedException(Service);
        }

        using var _ = await LockAsync(account.Id, cancellationToken);

        // Meals of a different Fitatu user must not mix with the new ones.
        await db.EatenDays
            .Where(d => d.AccountId == account.Id
                && !db.Connections.Any(c => c.AccountId == account.Id && c.Service == Service && c.ExternalUserId == login.UserId))
            .ExecuteDeleteAsync(cancellationToken);
        await db.HistoryImports
            .Where(i => i.AccountId == account.Id
                && !db.Connections.Any(c => c.AccountId == account.Id && c.Service == Service && c.ExternalUserId == login.UserId))
            .ExecuteDeleteAsync(cancellationToken);

        await connections.SaveAsync(account.Id, Service, login.UserId, login.Token, login.RefreshToken, cancellationToken);
    }

    /// <summary>Removes the connection and the meals drawn from it. They can be fetched again after reconnecting.</summary>
    public async Task DisconnectAsync(Guid accountId, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);
        await connections.RemoveAsync(accountId, Service, cancellationToken);
        await db.EatenDays.Where(d => d.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await db.HistoryImports.Where(i => i.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>Reads what is stored without waiting for Fitatu, and starts fetching anything newer.</summary>
    /// <param name="isFollowing">The page only follows a fetch, so what is stored by now is new enough.</param>
    public async Task<MealsReading> ReadDayAsync(Account account, DateOnly date, bool isFollowing, CancellationToken cancellationToken)
    {
        FetchKey? key = null;
        try
        {
            var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
            key = new FetchKey(account.Id, DataSource.Meals, credentials.ConnectedAt, date);
        }
        catch (ConnectionUnavailableException)
        {
            // Meals fetched earlier are there all the same.
        }

        // Asked before reading. The other way round, a fetch that ends in between would leave old meals that look new.
        var state = key is null ? UpdateState.Expired : fetches.GetState(key);
        var hasFailed = key is not null && fetches.HasFailed(key);
        var stored = (await GetStoredAsync(account.Id, date, date, cancellationToken)).GetValueOrDefault(date);
        var ready = stored is { Status: EatenDayStatus.Ready, Meals: not null } ? stored : null;
        var end = DayCalendar.RangeOf(date, account.GetTimeZone()).End;
        var isFinal = ready?.UpdatedAt >= end;
        if (key is null)
        {
            // Without any meals the day says by itself that there is no connection.
            return new MealsReading(stored?.Meals, stored?.Meals is null ? UpdateState.Done : state, isFinal, !HasFood(stored));
        }

        var now = clock.GetUtcNow();
        var freshFor = isFinal && now - end > TimeSpan.FromDays(DaysStillFilledIn) ? OldDayFreshFor : FreshFor;

        // A day that has ended needs one more look at what was entered until its end.
        var isNewEnough = ready is not null && (isFinal || now < end) && (isFollowing || now - ready.UpdatedAt < freshFor);
        if (state == UpdateState.Done && !isNewEnough)
        {
            _ = fetches.Start(key, (services, stopping) => services.GetRequiredService<FitatuMeals>().FetchDayAsync(account, date, stopping));
            state = UpdateState.Checking;
        }

        return new MealsReading(stored?.Meals, state, isFinal, !isFinal && CannotAnswer(stored, hasFailed));
    }

    /// <summary>The same for many days as they are stored, without fetching any of them.</summary>
    public async Task<IReadOnlyDictionary<DateOnly, MealsReading>> ReadStoredDaysAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        DateTimeOffset? connectedAt = null;
        try
        {
            connectedAt = (await connections.GetCredentialsAsync(account.Id, Service, cancellationToken)).ConnectedAt;
        }
        catch (ConnectionUnavailableException)
        {
            // Meals fetched earlier are there all the same.
        }

        var timeZone = account.GetTimeZone();
        var stored = await GetStoredAsync(account.Id, from, to, cancellationToken);
        var readings = new Dictionary<DateOnly, MealsReading>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var day = stored.GetValueOrDefault(date);
            var isFinal = day is { Status: EatenDayStatus.Ready, Meals: not null } && day.UpdatedAt >= DayCalendar.RangeOf(date, timeZone).End;
            var cannotAnswer = connectedAt is { } connected
                ? !isFinal && CannotAnswer(day, fetches.HasFailed(new FetchKey(account.Id, DataSource.Meals, connected, date)))
                : !HasFood(day);
            readings[date] = new MealsReading(day?.Meals, UpdateState.Done, isFinal, cannotAnswer);
        }

        return readings;
    }

    /// <summary>For a connection that works. As long as Fitatu is only slow, its first answer is worth waiting for.</summary>
    private static bool CannotAnswer(EatenDay? stored, bool hasFailed)
        => !HasFood(stored) && (hasFailed || stored?.Status == EatenDayStatus.Error);

    private static bool HasFood(EatenDay? stored) => stored?.Meals?.Any(meal => meal.Items.Count > 0) ?? false;

    /// <summary>Fetches a day from Fitatu and stores it.</summary>
    public async Task<IReadOnlyList<Meal>> FetchDayAsync(Account account, DateOnly date, CancellationToken cancellationToken)
    {
        var client = clients.CreateFitatuClient(account);
        var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);
        credentials = await RenewEarlyAsync(account.Id, client, credentials, cancellationToken);

        IReadOnlyList<Meal> meals;
        try
        {
            meals = await GetMealsAsync(client, date, credentials, cancellationToken);
        }
        catch (ServiceUnauthorizedException)
        {
            credentials = await RenewAsync(account.Id, client, credentials, cancellationToken);
            meals = await RetryWithNewTokenAsync(client, date, credentials, cancellationToken);
        }

        await StoreAsync(account.Id, date, credentials, EatenDayStatus.Ready, meals, cancellationToken);
        return meals;
    }

    /// <summary>Fetches many days and stores them all at once. Only for the demo, whose meals are made up on the spot.</summary>
    public async Task FetchDaysAsync(Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var client = clients.CreateFitatuClient(account);
        var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);

        using var _ = await LockAsync(account.Id, cancellationToken);
        var stored = await db.EatenDays
            .Where(d => d.AccountId == account.Id && d.Date >= from && d.Date <= to)
            .ToDictionaryAsync(d => d.Date, cancellationToken);

        for (var date = from; date <= to; date = date.AddDays(1))
        {
            if (!stored.TryGetValue(date, out var day))
            {
                day = new EatenDay { AccountId = account.Id, Date = date };
                db.EatenDays.Add(day);
            }

            day.Status = EatenDayStatus.Ready;
            day.Meals = await client.GetMealsAsync(credentials.ExternalUserId!, date, credentials.Token, cancellationToken);
            day.UpdatedAt = clock.GetUtcNow();
        }

        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    /// <summary>Records that fetching a day is about to start or has failed. Meals fetched earlier are kept.</summary>
    public async Task SetStatusAsync(Guid accountId, DateOnly date, EatenDayStatus status, CancellationToken cancellationToken)
    {
        var credentials = await connections.GetCredentialsAsync(accountId, Service, cancellationToken);
        await StoreAsync(accountId, date, credentials, status, meals: null, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<DateOnly, EatenDay>> GetStoredAsync(
        Guid accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => await db.EatenDays
            .AsNoTracking()
            .Where(d => d.AccountId == accountId && d.Date >= from && d.Date <= to)
            .ToDictionaryAsync(d => d.Date, cancellationToken);

    /// <summary>
    /// Gets a new token shortly before the old one ends, so that no request fails because of it. When that does not
    /// work out, the old one is still good, and the connection is not given up.
    /// </summary>
    private async Task<ConnectionCredentials> RenewEarlyAsync(
        Guid accountId, IFitatuClient client, ConnectionCredentials credentials, CancellationToken cancellationToken)
    {
        if (!renewals.IsDue(accountId, credentials.Token))
        {
            return credentials;
        }

        using var _ = await LockAsync(accountId, cancellationToken);
        var current = await connections.GetCredentialsAsync(accountId, Service, cancellationToken);
        if (!renewals.IsDue(accountId, current.Token))
        {
            return current;
        }

        renewals.Remember(accountId);
        try
        {
            return await RequestTokenAsync(accountId, client, current);
        }
        catch (Exception ex) when (ex is ServiceUnauthorizedException or ServiceUnavailableException)
        {
            logger.LogWarning(ex, "Renewing the Fitatu token early failed. The present one is used until it ends");
            return current;
        }
    }

    /// <summary>Gets a new token after the service has refused the present one.</summary>
    private async Task<ConnectionCredentials> RenewAsync(
        Guid accountId, IFitatuClient client, ConnectionCredentials rejected, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);

        // Another request may have renewed the token while this one waited.
        var current = await connections.GetCredentialsAsync(accountId, Service, cancellationToken);
        if (current.Token != rejected.Token)
        {
            return current;
        }

        try
        {
            return await RequestTokenAsync(accountId, client, current);
        }
        catch (ServiceUnauthorizedException ex)
        {
            // Both tokens are refused, so only the person can help. Says when the token should have ended, never the token.
            logger.LogWarning(
                ex,
                "Fitatu refused to renew a connection made at {ConnectedAt}, whose token was good from {From} until {Until}",
                current.ConnectedAt,
                JwtParser.FindLifetime(current.Token)?.From,
                JwtParser.FindLifetime(current.Token)?.Until);
            await connections.MarkExpiredAsync(accountId, Service, current.ConnectedAt, CancellationToken.None);
            throw new ConnectionUnavailableException(Service, ConnectionStatus.Expired);
        }
    }

    private async Task<ConnectionCredentials> RequestTokenAsync(Guid accountId, IFitatuClient client, ConnectionCredentials current)
    {
        if (current.RefreshToken is null)
        {
            throw new ServiceUnauthorizedException(Service);
        }

        // Once Fitatu has issued new tokens the old ones may stop working, so finish even if the caller gives up.
        var login = await ServiceCall.WithinAsync(
            Service,
            options.Value.MealsLimit,
            limited => client.RefreshTokenAsync(current.ExternalUserId!, current.RefreshToken, limited),
            CancellationToken.None);
        await connections.ReplaceTokensAsync(accountId, Service, login.Token, login.RefreshToken, CancellationToken.None);
        return current with { Token = login.Token, RefreshToken = login.RefreshToken };
    }

    private Task<IReadOnlyList<Meal>> GetMealsAsync(
        IFitatuClient client, DateOnly date, ConnectionCredentials credentials, CancellationToken cancellationToken)
        => ServiceCall.WithinAsync(
            Service,
            options.Value.MealsLimit,
            limited => client.GetMealsAsync(credentials.ExternalUserId!, date, credentials.Token, limited),
            cancellationToken);

    private async Task<IReadOnlyList<Meal>> RetryWithNewTokenAsync(
        IFitatuClient client, DateOnly date, ConnectionCredentials credentials, CancellationToken cancellationToken)
    {
        try
        {
            return await GetMealsAsync(client, date, credentials, cancellationToken);
        }
        catch (ServiceUnauthorizedException ex)
        {
            // Fitatu has just issued this token, so the connection works and something else is wrong.
            throw new ServiceUnavailableException(Service, ex);
        }
    }

    private async Task StoreAsync(
        Guid accountId,
        DateOnly date,
        ConnectionCredentials source,
        EatenDayStatus status,
        IReadOnlyList<Meal>? meals,
        CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);

        // The person may have disconnected, or connected someone else's Fitatu, while the day was being fetched.
        var current = await connections.GetCredentialsAsync(accountId, Service, cancellationToken);
        if (current.ExternalUserId != source.ExternalUserId)
        {
            throw new ConnectionUnavailableException(Service, ConnectionStatus.Disconnected);
        }

        var day = await db.EatenDays.SingleOrDefaultAsync(d => d.AccountId == accountId && d.Date == date, cancellationToken);
        if (day is null)
        {
            day = new EatenDay { AccountId = accountId, Date = date };
            db.EatenDays.Add(day);
        }

        day.Status = status;
        day.Meals = meals ?? day.Meals;
        day.UpdatedAt = clock.GetUtcNow();

        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    private Task<IDisposable> LockAsync(Guid accountId, CancellationToken cancellationToken)
        => locks.AcquireAsync(accountId, "fitatu", cancellationToken);
}
