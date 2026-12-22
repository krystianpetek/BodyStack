using BodyStack.Server.Application.Demo;

namespace BodyStack.Server.Infrastructure.Background;

/// <summary>Recalculates months for visitors of the demo, several at a time and slowly enough to watch.</summary>
public sealed class DemoRecalculationWorker(DemoRecalculationQueue queue, MonthRecalculator recalculator) : BackgroundService
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(4);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Parallel.ForEachAsync(
            queue.DequeueAllAsync(stoppingToken),
            new ParallelOptions { MaxDegreeOfParallelism = DemoRecalculationQueue.MaxRunning, CancellationToken = stoppingToken },
            async (recalculation, cancellationToken) =>
            {
                using (recalculation)
                {
                    var job = recalculation.Job;
                    await recalculator.RunAsync(job, Duration / job.Month.LastDay.Day, cancellationToken);
                }
            });
}
