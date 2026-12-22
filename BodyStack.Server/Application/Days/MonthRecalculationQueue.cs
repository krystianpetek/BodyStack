using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using BodyStack.Server.Domain.Days;

namespace BodyStack.Server.Application.Days;

/// <param name="ListenerId">Who gets the progress, see <see cref="Realtime.ListenerIdProvider"/>.</param>
public sealed record MonthRecalculation(Guid AccountId, YearMonth Month, string ListenerId);

public sealed class MonthRecalculationQueue
{
    private readonly Channel<MonthRecalculation> _channel = Channel.CreateUnbounded<MonthRecalculation>();
    private readonly ConcurrentDictionary<MonthRecalculation, bool> _waiting = new();

    /// <summary>Does nothing when the same month of the same account is already waiting.</summary>
    public void Enqueue(MonthRecalculation job)
    {
        if (_waiting.TryAdd(job, true))
        {
            _channel.Writer.TryWrite(job);
        }
    }

    public async IAsyncEnumerable<MonthRecalculation> DequeueAllAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var job in _channel.Reader.ReadAllAsync(cancellationToken))
        {
            _waiting.TryRemove(job, out _);
            yield return job;
        }
    }
}
