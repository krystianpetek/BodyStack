using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Imports;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Imports;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace BodyStack.Server.Infrastructure.Background;

/// <summary>
/// Imports whole histories, one day at a time. Accounts take turns. It has nothing in common with recalculating a month,
/// so neither waits for the other.
/// </summary>
public sealed class HistoryImportWorker(
    IServiceScopeFactory scopes,
    HistoryImportSignal signal,
    BackgroundFetches fetches,
    IHubContext<MonthHub, IMonthClient> hub,
    IOptions<HistoryImportOptions> options,
    TimeProvider clock,
    ILogger<HistoryImportWorker> logger) : BackgroundService
{
    // Only for the time the server runs. After a restart each import gets all its attempts again.
    private readonly Dictionary<Guid, Failures> _failures = [];

    /// <summary>How soon to look again whether a person still waits for a day.</summary>
    private static readonly TimeSpan LookAgain = TimeSpan.FromMilliseconds(250);

    /// <param name="Count">In a row.</param>
    /// <param name="NotBefore">When the import is worth another try.</param>
    private readonly record struct Failures(int Count, DateTimeOffset NotBefore);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunNextAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Most likely the database is away, which stops every import. They are still marked as running, so they go on later.
                logger.LogError(ex, "Importing history failed");
                await Task.Delay(options.Value.PauseAfterFailure, stoppingToken);
            }
        }
    }

    /// <summary>Imports one day of the account that waited longest. When there is nothing to do, waits until there is.</summary>
    private async Task RunNextAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // An account that has just failed waits without keeping the others.
        var now = clock.GetUtcNow();
        var waiting = _failures.Where(failed => failed.Value.NotBefore > now).Select(failed => failed.Key).ToList();

        // A day that somebody has opened goes first. Fetches have a time limit, so this ends.
        var opened = fetches.GetAccountsFetching(DataSource.Meals);
        var import = await db.HistoryImports.AsNoTracking()
            .Where(i => i.Status == HistoryImportStatus.Running && !waiting.Contains(i.AccountId) && !opened.Contains(i.AccountId))
            .OrderBy(i => i.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (import is null)
        {
            var untilNext = opened.Count > 0 ? LookAgain
                : waiting.Count == 0 ? Timeout.InfiniteTimeSpan
                : waiting.Min(id => _failures[id].NotBefore) - now;
            await signal.WaitAsync(untilNext, cancellationToken);
            return;
        }

        var account = await db.Users.AsNoTracking().SingleAsync(a => a.Id == import.AccountId, cancellationToken);
        var reached = import.NextDate;
        var pause = TimeSpan.Zero;
        var failed = false;
        try
        {
            var askedFitatu = import.WatchDone
                ? await ImportDayAsync(scope.ServiceProvider, account, import, cancellationToken)
                : await ImportWatchAsync(scope.ServiceProvider, account, import, cancellationToken);
            _failures.Remove(account.Id);
            pause = askedFitatu ? options.Value.PauseBetweenDays : TimeSpan.Zero;
        }
        catch (Exception ex) when (ex is ServiceUnavailableException || IsRefusedWrite(ex))
        {
            failed = true;
            CountFailure(import, ex);
        }
        catch (ConnectionUnavailableException ex)
        {
            GiveUp(import, ex.ErrorCode);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or DbUpdateException or System.Data.Common.DbException))
        {
            logger.LogError(ex, "Importing the history of {Date} failed", reached);
            GiveUp(import, "unexpected");
        }

        import.UpdatedAt = clock.GetUtcNow();
        if (await SaveAsync(db, import, reached, cancellationToken) && (pause > TimeSpan.Zero || failed || IsWorthTelling(import, reached)))
        {
            await hub.Clients.User(account.Id.ToString()).HistoryProgress(HistoryImportView.From(import));
        }

        // Fitatu is one service for all accounts, so this pause is for everybody.
        await Task.Delay(pause, cancellationToken);
    }

    private void CountFailure(HistoryImport import, Exception ex)
    {
        var count = _failures.GetValueOrDefault(import.AccountId).Count + 1;
        logger.LogWarning(ex, "Importing the history of {Date} failed {Count} times in a row", import.NextDate, count);
        if (count >= options.Value.MaxFailures)
        {
            GiveUp(import, (ex as DomainException)?.ErrorCode ?? "unexpected");
            return;
        }

        var pause = options.Value.PauseAfterFailure * Math.Pow(2, count - 1);
        _failures[import.AccountId] = new Failures(count, clock.GetUtcNow() + pause);
    }

    /// <summary>
    /// Whether the database works, but does not take what the import wants to store. Trying again will hardly help, and
    /// it concerns only this account.
    /// </summary>
    private static bool IsRefusedWrite(Exception ex)
        => (ex as PostgresException ?? ex.InnerException as PostgresException) is { IsTransient: false };

    /// <summary>Suunto exports everything at once. Reading it stores the nights and workouts.</summary>
    private static async Task<bool> ImportWatchAsync(
        IServiceProvider services, Account account, HistoryImport import, CancellationToken cancellationToken)
    {
        var watch = await services.GetRequiredService<SuuntoWatch>().TryGetDataAsync(account, cancellationToken);
        import.WatchDone = true;
        import.FirstWatchDate = watch?.FirstMoment is { } first ? DayCalendar.DateOf(first, account.GetTimeZone()) : null;

        var fitatu = await services.GetRequiredService<ConnectionStore>()
            .GetStatusAsync(account.Id, ConnectionService.Fitatu, cancellationToken);
        if (fitatu == ConnectionStatus.Disconnected)
        {
            // There are no meals to look for, and the watch data is complete.
            import.NextDate = import.FirstWatchDate ?? import.NextDate;
            import.Status = HistoryImportStatus.Finished;
        }

        return false;
    }

    /// <returns>Whether Fitatu was asked. A day that was fetched after it had ended does not change any more.</returns>
    private static async Task<bool> ImportDayAsync(
        IServiceProvider services, Account account, HistoryImport import, CancellationToken cancellationToken)
    {
        var fitatu = services.GetRequiredService<FitatuMeals>();
        var date = import.NextDate;

        var stored = await fitatu.GetStoredAsync(account.Id, date, date, cancellationToken);
        var isFinal = stored.GetValueOrDefault(date) is { Status: EatenDayStatus.Ready, Meals: not null } day
            && day.UpdatedAt >= DayCalendar.RangeOf(date, account.GetTimeZone()).End;

        var meals = isFinal ? stored[date].Meals! : await fitatu.FetchDayAsync(account, date, cancellationToken);
        import.Advance(hasMeals: meals.Any(meal => meal.Items.Count > 0));
        return !isFinal;
    }

    private void GiveUp(HistoryImport import, string errorCode)
    {
        // When the person starts it again, it gets all its attempts again.
        _failures.Remove(import.AccountId);
        import.Status = HistoryImportStatus.Failed;
        import.ErrorCode = errorCode;
    }

    /// <returns>False when the person stopped the import, or disconnected, while the day was being fetched.</returns>
    private static async Task<bool> SaveAsync(
        AppDbContext db, HistoryImport import, DateOnly reached, CancellationToken cancellationToken)
        => await db.HistoryImports
            .Where(i => i.AccountId == import.AccountId
                && i.StartedAt == import.StartedAt
                && i.NextDate == reached
                && i.Status == HistoryImportStatus.Running)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(i => i.Status, import.Status)
                    .SetProperty(i => i.NextDate, import.NextDate)
                    .SetProperty(i => i.EmptyDays, import.EmptyDays)
                    .SetProperty(i => i.WatchDone, import.WatchDone)
                    .SetProperty(i => i.FirstWatchDate, import.FirstWatchDate)
                    .SetProperty(i => i.FirstMealDate, import.FirstMealDate)
                    .SetProperty(i => i.ErrorCode, import.ErrorCode)
                    .SetProperty(i => i.UpdatedAt, import.UpdatedAt),
                cancellationToken) == 1;

    /// <summary>Days that are stored already go by too fast to look at, so only their months are reported.</summary>
    private static bool IsWorthTelling(HistoryImport import, DateOnly reached)
        => import.Status != HistoryImportStatus.Running
            || import.NextDate == reached
            || import.NextDate.Month != reached.Month;
}
