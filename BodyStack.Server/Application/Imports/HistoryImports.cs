using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Imports;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Imports;

/// <summary>Starts, stops and describes the import of an account's whole history. The worker does the fetching.</summary>
public sealed class HistoryImports(
    AppDbContext db, ConnectionStore connections, AccountLocks locks, HistoryImportSignal signal, TimeProvider clock)
{
    public async Task<HistoryImportView> GetAsync(Guid accountId, CancellationToken cancellationToken)
        => HistoryImportView.From(await FindAsync(accountId, cancellationToken));

    /// <summary>Goes on with an import that was stopped or gave up. Otherwise starts from today. Does nothing when it is running.</summary>
    /// <exception cref="ConnectionUnavailableException">There is no service to import from.</exception>
    public async Task StartAsync(Account account, CancellationToken cancellationToken)
    {
        await RequireConnectionAsync(account.Id, cancellationToken);

        using var _ = await locks.AcquireAsync(account.Id, "history-import", cancellationToken);
        var now = clock.GetUtcNow();
        var import = await FindAsync(account.Id, cancellationToken);

        switch (import?.Status)
        {
            case HistoryImportStatus.Running:
                return;

            case HistoryImportStatus.Stopped or HistoryImportStatus.Failed:
                await db.HistoryImports.Where(i => i.AccountId == account.Id).ExecuteUpdateAsync(
                    set => set
                        .SetProperty(i => i.Status, HistoryImportStatus.Running)
                        .SetProperty(i => i.ErrorCode, (string?)null)
                        .SetProperty(i => i.WatchDone, false)
                        .SetProperty(i => i.UpdatedAt, now),
                    cancellationToken);
                break;

            default:
                await db.HistoryImports.Where(i => i.AccountId == account.Id).ExecuteDeleteAsync(cancellationToken);
                var today = DayCalendar.DateOf(now, account.GetTimeZone());
                db.HistoryImports.Add(new HistoryImport
                {
                    AccountId = account.Id,
                    Status = HistoryImportStatus.Running,
                    NewestDate = today,
                    NextDate = today,
                    StartedAt = now,
                    UpdatedAt = now,
                });
                await db.SaveChangesAsync(cancellationToken);
                break;
        }

        signal.Raise();
    }

    /// <summary>What was fetched so far stays.</summary>
    public Task StopAsync(Guid accountId, CancellationToken cancellationToken)
        => db.HistoryImports
            .Where(i => i.AccountId == accountId && i.Status == HistoryImportStatus.Running)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.Status, HistoryImportStatus.Stopped), cancellationToken);

    private Task<HistoryImport?> FindAsync(Guid accountId, CancellationToken cancellationToken)
        => db.HistoryImports.AsNoTracking().SingleOrDefaultAsync(i => i.AccountId == accountId, cancellationToken);

    private async Task RequireConnectionAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var fitatu = await connections.GetStatusAsync(accountId, ConnectionService.Fitatu, cancellationToken);
        var suunto = await connections.GetStatusAsync(accountId, ConnectionService.Suunto, cancellationToken);
        if (fitatu == ConnectionStatus.Expired)
        {
            throw new ConnectionUnavailableException(ConnectionService.Fitatu, fitatu);
        }

        if (fitatu == ConnectionStatus.Disconnected && suunto != ConnectionStatus.Connected)
        {
            throw suunto == ConnectionStatus.Expired
                ? new ConnectionUnavailableException(ConnectionService.Suunto, suunto)
                : new ConnectionUnavailableException(ConnectionService.Fitatu, fitatu);
        }
    }
}

/// <summary>Wakes the worker up when there is something new to import.</summary>
public sealed class HistoryImportSignal : IDisposable
{
    private readonly SemaphoreSlim _raised = new(0);

    public void Raise() => _raised.Release();

    /// <param name="longest">Waits at most this long.</param>
    public Task WaitAsync(TimeSpan longest, CancellationToken cancellationToken) => _raised.WaitAsync(longest, cancellationToken);

    public void Dispose() => _raised.Dispose();
}

public sealed class HistoryImportOptions
{
    /// <summary>Pause after each day fetched from Fitatu. The service is not ours, so the import takes its time.</summary>
    public TimeSpan PauseBetweenDays { get; set; } = TimeSpan.FromSeconds(1.5);

    /// <summary>How long an import waits after its first failure. It doubles with each one that follows. Other accounts go on.</summary>
    public TimeSpan PauseAfterFailure { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>After this many failures in a row the import gives up until the person starts it again.</summary>
    public int MaxFailures { get; set; } = 5;
}
