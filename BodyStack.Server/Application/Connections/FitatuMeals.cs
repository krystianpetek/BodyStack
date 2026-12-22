using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Integrations.Fitatu;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Connections;

/// <summary>An account's Fitatu connection and the meals drawn from it.</summary>
public sealed class FitatuMeals(
    AppDbContext db,
    ConnectionStore connections,
    IServiceClientFactory clients,
    AccountLocks locks,
    TimeProvider clock)
{
    private const ConnectionService Service = ConnectionService.Fitatu;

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

    /// <summary>Fetches a day from Fitatu and stores it.</summary>
    public async Task<IReadOnlyList<Meal>> FetchDayAsync(Account account, DateOnly date, CancellationToken cancellationToken)
    {
        var client = clients.CreateFitatuClient(account);
        var credentials = await connections.GetCredentialsAsync(account.Id, Service, cancellationToken);

        IReadOnlyList<Meal> meals;
        try
        {
            meals = await client.GetMealsAsync(credentials.ExternalUserId!, date, credentials.Token, cancellationToken);
        }
        catch (ServiceUnauthorizedException)
        {
            credentials = await RefreshTokenAsync(account.Id, client, credentials, cancellationToken);
            meals = await RetryWithNewTokenAsync(account.Id, client, date, credentials, cancellationToken);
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

    private async Task<ConnectionCredentials> RefreshTokenAsync(
        Guid accountId, IFitatuClient client, ConnectionCredentials rejected, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);

        // Another request may have refreshed the token while this one waited.
        var current = await connections.GetCredentialsAsync(accountId, Service, cancellationToken);
        if (current.Token != rejected.Token)
        {
            return current;
        }

        try
        {
            if (current.RefreshToken is null)
            {
                throw new ServiceUnauthorizedException(Service);
            }

            // Once Fitatu has issued new tokens the old ones may stop working, so finish even if the caller gives up.
            var login = await client.RefreshTokenAsync(current.ExternalUserId!, current.RefreshToken, CancellationToken.None);
            await connections.ReplaceTokensAsync(accountId, Service, login.Token, login.RefreshToken, CancellationToken.None);
            return current with { Token = login.Token, RefreshToken = login.RefreshToken };
        }
        catch (ServiceUnauthorizedException)
        {
            throw await ExpireAsync(accountId, current);
        }
    }

    private async Task<IReadOnlyList<Meal>> RetryWithNewTokenAsync(
        Guid accountId, IFitatuClient client, DateOnly date, ConnectionCredentials credentials, CancellationToken cancellationToken)
    {
        try
        {
            return await client.GetMealsAsync(credentials.ExternalUserId!, date, credentials.Token, cancellationToken);
        }
        catch (ServiceUnauthorizedException)
        {
            throw await ExpireAsync(accountId, credentials);
        }
    }

    private async Task<ConnectionUnavailableException> ExpireAsync(Guid accountId, ConnectionCredentials credentials)
    {
        await connections.MarkExpiredAsync(accountId, Service, credentials.ConnectedAt, CancellationToken.None);
        return new ConnectionUnavailableException(Service, ConnectionStatus.Expired);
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
