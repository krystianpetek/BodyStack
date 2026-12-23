using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Connections;

public sealed record ConnectionCredentials(
    string? ExternalUserId,
    string Token,
    string? RefreshToken,
    DateTimeOffset ConnectedAt,
    DateTimeOffset? FetchedAt);

/// <summary>Stores each account's connections, with the tokens encrypted.</summary>
public sealed class ConnectionStore(AppDbContext db, ConnectionTokenProtector protector, TimeProvider clock)
{
    public async Task<ConnectionStatus> GetStatusAsync(Guid accountId, ConnectionService service, CancellationToken cancellationToken)
    {
        var connection = await FindAsync(accountId, service, cancellationToken);
        return connection is null ? ConnectionStatus.Disconnected
            : TryRead(connection) is null ? ConnectionStatus.Expired
            : ConnectionStatus.Connected;
    }

    /// <exception cref="ConnectionUnavailableException">The connection is missing or expired.</exception>
    public async Task<ConnectionCredentials> GetCredentialsAsync(
        Guid accountId, ConnectionService service, CancellationToken cancellationToken)
    {
        var connection = await FindAsync(accountId, service, cancellationToken)
            ?? throw new ConnectionUnavailableException(service, ConnectionStatus.Disconnected);

        return TryRead(connection)
            ?? throw new ConnectionUnavailableException(service, ConnectionStatus.Expired);
    }

    /// <summary>When the service was connected, also when the connection has expired since. Null without one.</summary>
    public Task<DateTimeOffset?> GetConnectedAtAsync(Guid accountId, ConnectionService service, CancellationToken cancellationToken)
        => db.Connections
            .Where(c => c.AccountId == accountId && c.Service == service)
            .Select(c => (DateTimeOffset?)c.ConnectedAt)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task SaveAsync(
        Guid accountId,
        ConnectionService service,
        string? externalUserId,
        string token,
        string? refreshToken,
        CancellationToken cancellationToken)
    {
        var connection = await db.Connections.FindAsync([accountId, service], cancellationToken);
        if (connection is null)
        {
            connection = new Connection { AccountId = accountId, Service = service, ProtectedToken = "" };
            db.Connections.Add(connection);
        }

        connection.ExternalUserId = externalUserId;
        connection.ConnectedAt = clock.GetUtcNow();
        connection.ExpiredAt = null;
        connection.FetchedAt = null;
        SetTokens(connection, token, refreshToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ReplaceTokensAsync(
        Guid accountId, ConnectionService service, string token, string? refreshToken, CancellationToken cancellationToken)
    {
        var connection = await db.Connections.SingleAsync(
            c => c.AccountId == accountId && c.Service == service, cancellationToken);
        SetTokens(connection, token, refreshToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkExpiredAsync(
        Guid accountId, ConnectionService service, DateTimeOffset connectedAt, CancellationToken cancellationToken)
    {
        // Comparing ConnectedAt keeps a late failure from expiring a connection the person has just renewed.
        await db.Connections
            .Where(c => c.AccountId == accountId && c.Service == service && c.ConnectedAt == connectedAt)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.ExpiredAt, clock.GetUtcNow()), cancellationToken);
    }

    /// <summary>Remembers that data from the service has just been stored.</summary>
    public async Task SetFetchedAsync(Guid accountId, ConnectionService service, CancellationToken cancellationToken)
        => await db.Connections
            .Where(c => c.AccountId == accountId && c.Service == service)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.FetchedAt, clock.GetUtcNow()), cancellationToken);

    /// <summary>When data from the service was last stored. Null when it never was, or there is no connection.</summary>
    public Task<DateTimeOffset?> GetFetchedAtAsync(Guid accountId, ConnectionService service, CancellationToken cancellationToken)
        => db.Connections
            .Where(c => c.AccountId == accountId && c.Service == service)
            .Select(c => c.FetchedAt)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task RemoveAsync(Guid accountId, ConnectionService service, CancellationToken cancellationToken)
    {
        await db.Connections
            .Where(c => c.AccountId == accountId && c.Service == service)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private Task<Connection?> FindAsync(Guid accountId, ConnectionService service, CancellationToken cancellationToken)
        => db.Connections
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.AccountId == accountId && c.Service == service, cancellationToken);

    private void SetTokens(Connection connection, string token, string? refreshToken)
    {
        connection.ProtectedToken = protector.Protect(connection.AccountId, connection.Service, token);
        connection.ProtectedRefreshToken = refreshToken is null
            ? null
            : protector.Protect(connection.AccountId, connection.Service, refreshToken);
    }

    private ConnectionCredentials? TryRead(Connection connection)
    {
        if (connection.ExpiredAt is not null)
        {
            return null;
        }

        var token = protector.Unprotect(connection.AccountId, connection.Service, connection.ProtectedToken);
        var refreshToken = connection.ProtectedRefreshToken is null
            ? null
            : protector.Unprotect(connection.AccountId, connection.Service, connection.ProtectedRefreshToken);

        return token is null
            ? null
            : new ConnectionCredentials(connection.ExternalUserId, token, refreshToken, connection.ConnectedAt, connection.FetchedAt);
    }
}
