using BodyStack.Server.Application.Days;

namespace BodyStack.Server.Infrastructure.Background;

/// <summary>Recalculates months of real accounts, one at a time.</summary>
public sealed class MonthRecalculationWorker(MonthRecalculationQueue queue, MonthRecalculator recalculator) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.DequeueAllAsync(stoppingToken))
        {
            await recalculator.RunAsync(job, pauseBeforeDay: TimeSpan.Zero, stoppingToken);
        }
    }
}
