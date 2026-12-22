using System.Threading.Channels;
using System.Threading.RateLimiting;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Application.Demo;

/// <summary>A recalculation started by a visitor. Dispose it when it is done, so that the next one may start.</summary>
public sealed class DemoRecalculation(MonthRecalculation job, params RateLimitLease[] slots) : IDisposable
{
    public MonthRecalculation Job { get; } = job;

    public void Dispose()
    {
        foreach (var slot in slots)
        {
            slot.Dispose();
        }
    }
}

/// <summary>
/// Recalculations started in the demo. They have their own queue so that they never keep a real account waiting, and
/// limits so that visitors cannot keep each other waiting.
/// </summary>
public sealed class DemoRecalculationQueue : IDisposable
{
    public const int MaxRunning = 5;
    public const int MaxStartsPerVisitor = 6;
    private const int MaxStarts = 60;

    private static readonly TimeSpan VisitorWindow = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly Channel<DemoRecalculation> _channel = Channel.CreateUnbounded<DemoRecalculation>();

    private readonly PartitionedRateLimiter<string> _runningPerVisitor = PartitionedRateLimiter.Create<string, string>(
        visitor => RateLimitPartition.GetConcurrencyLimiter(visitor, _ => new() { PermitLimit = 1 }));

    private readonly ConcurrencyLimiter _running = new(new() { PermitLimit = MaxRunning });

    private readonly PartitionedRateLimiter<string> _startsPerVisitor = PartitionedRateLimiter.Create<string, string>(
        visitor => RateLimitPartition.GetFixedWindowLimiter(
            visitor, _ => new() { PermitLimit = MaxStartsPerVisitor, Window = VisitorWindow }));

    private readonly FixedWindowRateLimiter _starts = new(new() { PermitLimit = MaxStarts, Window = Window });

    /// <exception cref="DemoLimitException">The visitor, or all visitors together, reached a limit.</exception>
    public void Enqueue(MonthRecalculation job)
    {
        var visitor = job.ListenerId;

        var ownSlot = Require(_runningPerVisitor.AttemptAcquire(visitor), "recalculation_running");
        var sharedSlot = Require(_running.AttemptAcquire(), "demo_busy", ownSlot);
        Require(_startsPerVisitor.AttemptAcquire(visitor), "recalculation_limit", ownSlot, sharedSlot);
        Require(_starts.AttemptAcquire(), "demo_busy", ownSlot, sharedSlot);

        _channel.Writer.TryWrite(new DemoRecalculation(job, ownSlot, sharedSlot));
    }

    public IAsyncEnumerable<DemoRecalculation> DequeueAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);

    public void Dispose()
    {
        _runningPerVisitor.Dispose();
        _running.Dispose();
        _startsPerVisitor.Dispose();
        _starts.Dispose();
    }

    /// <summary>Gives back the slots already taken when the next one is refused.</summary>
    private static RateLimitLease Require(RateLimitLease lease, string errorCode, params RateLimitLease[] taken)
    {
        if (lease.IsAcquired)
        {
            return lease;
        }

        foreach (var slot in taken)
        {
            slot.Dispose();
        }

        // A running recalculation does not say when it ends, but it never takes longer than this.
        throw new DemoLimitException(
            errorCode,
            lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : TimeSpan.FromSeconds(5));
    }
}
