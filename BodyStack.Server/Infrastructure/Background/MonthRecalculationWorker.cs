using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Realtime;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;

namespace BodyStack.Server.Infrastructure.Background;

/// <summary>Fetches a whole month of meals again, one job at a time, and tells the account about the progress.</summary>
public sealed class MonthRecalculationWorker(
    IServiceScopeFactory scopes,
    MonthRecalculationQueue queue,
    IHubContext<MonthHub, IMonthClient> hub,
    ILogger<MonthRecalculationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.DequeueAllAsync(stoppingToken))
        {
            try
            {
                await RecalculateAsync(job, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Recalculating {Month} failed", job.Month);
                await ReportAsync(job, done: 0, "unexpected", stoppingToken);
            }
        }
    }

    private async Task RecalculateAsync(MonthRecalculation job, CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var fitatu = scope.ServiceProvider.GetRequiredService<FitatuMeals>();
        var suunto = scope.ServiceProvider.GetRequiredService<SuuntoWatch>();

        var account = await accounts.FindByIdAsync(job.AccountId.ToString());
        if (account is null)
        {
            return;
        }

        suunto.Forget(account.Id);

        var done = 0;
        await ReportAsync(job, done, error: null, cancellationToken);

        foreach (var date in job.Month.Days())
        {
            try
            {
                await fitatu.SetStatusAsync(account.Id, date, EatenDayStatus.Pending, cancellationToken);
                if (await TryFetchDayAsync(fitatu, account, date, cancellationToken))
                {
                    await ClientOf(job).DayReady(new DayReady(date));
                }
            }
            catch (ConnectionUnavailableException ex)
            {
                await ReportAsync(job, done, ex.ErrorCode, cancellationToken);
                return;
            }

            done++;
            await ReportAsync(job, done, error: null, cancellationToken);
        }
    }

    private async Task<bool> TryFetchDayAsync(FitatuMeals fitatu, Account account, DateOnly date, CancellationToken cancellationToken)
    {
        try
        {
            await fitatu.FetchDayAsync(account, date, cancellationToken);
            return true;
        }
        catch (ServiceUnavailableException ex)
        {
            logger.LogWarning(ex, "Fetching meals for {Date} failed", date);
            await fitatu.SetStatusAsync(account.Id, date, EatenDayStatus.Error, cancellationToken);
            return false;
        }
    }

    private Task ReportAsync(MonthRecalculation job, int done, string? error, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ClientOf(job).Progress(new MonthProgress(job.Month.ToString(), done, job.Month.LastDay.Day, error));
    }

    private IMonthClient ClientOf(MonthRecalculation job) => hub.Clients.User(job.AccountId.ToString());
}
