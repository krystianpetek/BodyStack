using System.Threading.Channels;
using System.Threading.RateLimiting;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Application.Limits;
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

    // Several visitors can come from one address, such as an office.
    public const int MaxRunningPerAddress = 3;
    public const int MaxStartsPerAddress = 30;

    private const int MaxStarts = 60;

    private static readonly TimeSpan OwnWindow = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly Channel<DemoRecalculation> _channel = Channel.CreateUnbounded<DemoRecalculation>();

    private readonly PartitionedRateLimiter<string> _runningPerVisitor = LimitRunning(1);
    private readonly PartitionedRateLimiter<string> _runningPerAddress = LimitRunning(MaxRunningPerAddress);
    private readonly ConcurrencyLimiter _running = new(new() { PermitLimit = MaxRunning });

    private readonly PartitionedRateLimiter<string> _startsPerVisitor = LimitStarts(MaxStartsPerVisitor);
    private readonly PartitionedRateLimiter<string> _startsPerAddress = LimitStarts(MaxStartsPerAddress);
    private readonly FixedWindowRateLimiter _starts = new(new() { PermitLimit = MaxStarts, Window = Window });

    /// <exception cref="LimitReachedException">The visitor, their address, or all visitors together reached a limit.</exception>
    public void Enqueue(MonthRecalculation job, string address)
    {
        var visitor = job.ListenerId;

        var ownSlot = _runningPerVisitor.AttemptAcquire(visitor).Require("recalculation_running");
        var addressSlot = _runningPerAddress.AttemptAcquire(address).Require("demo_busy", ownSlot);
        var sharedSlot = _running.AttemptAcquire().Require("demo_busy", ownSlot, addressSlot);
        RateLimitLease[] slots = [ownSlot, addressSlot, sharedSlot];

        _startsPerVisitor.AttemptAcquire(visitor).Require("recalculation_limit", slots);
        _startsPerAddress.AttemptAcquire(address).Require("demo_busy", slots);
        _starts.AttemptAcquire().Require("demo_busy", slots);

        _channel.Writer.TryWrite(new DemoRecalculation(job, slots));
    }

    public IAsyncEnumerable<DemoRecalculation> DequeueAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);

    public void Dispose()
    {
        _runningPerVisitor.Dispose();
        _runningPerAddress.Dispose();
        _running.Dispose();
        _startsPerVisitor.Dispose();
        _startsPerAddress.Dispose();
        _starts.Dispose();
    }

    private static PartitionedRateLimiter<string> LimitRunning(int count)
        => PartitionedRateLimiter.Create<string, string>(
            key => RateLimitPartition.GetConcurrencyLimiter(key, _ => new() { PermitLimit = count }));

    private static PartitionedRateLimiter<string> LimitStarts(int count)
        => PartitionedRateLimiter.Create<string, string>(
            key => RateLimitPartition.GetFixedWindowLimiter(key, _ => new() { PermitLimit = count, Window = OwnWindow }));
}
