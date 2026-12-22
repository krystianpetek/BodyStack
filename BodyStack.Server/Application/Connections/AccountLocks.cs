using System.Collections.Concurrent;

namespace BodyStack.Server.Application.Connections;

/// <summary>
/// Lets one operation at a time change or load an account's data from a service. Works within one server process,
/// which is how BodyStack runs.
/// </summary>
public sealed class AccountLocks
{
    private readonly ConcurrentDictionary<(Guid AccountId, string Purpose), SemaphoreSlim> _locks = new();

    public async Task<IDisposable> AcquireAsync(Guid accountId, string purpose, CancellationToken cancellationToken)
    {
        var semaphore = _locks.GetOrAdd((accountId, purpose), _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        return new Release(semaphore);
    }

    private sealed class Release(SemaphoreSlim semaphore) : IDisposable
    {
        public void Dispose() => semaphore.Release();
    }
}
