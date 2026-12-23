using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace BodyStack.Server.Application.Connections;

/// <summary>What an account's data is made of.</summary>
public enum DataSource
{
    Meals,
    Watch,

    /// <summary>Everything from intervals.icu: weights, and what stands in for the other two (ADR 0008).</summary>
    Intervals,
}

/// <summary>How getting newer data than what is stored is going.</summary>
public enum UpdateState
{
    /// <summary>There is nothing to wait for.</summary>
    Done,

    Checking,

    /// <summary>The service did not answer a moment ago.</summary>
    Failed,

    /// <summary>Nothing newer comes until the person connects the service again. What is stored is shown.</summary>
    Expired,
}

/// <param name="ConnectedAt">Keeps what an earlier connection still brings, or failed to, apart from the present one.</param>
/// <param name="Date">Only for sources that are asked for one day at a time.</param>
public sealed record FetchKey(Guid AccountId, DataSource Source, DateTimeOffset ConnectedAt, DateOnly? Date = null);

public sealed class FetchOptions
{
    /// <summary>How long Fitatu may take for one day.</summary>
    public TimeSpan MealsLimit { get; set; } = TimeSpan.FromSeconds(45);

    /// <summary>Suunto sends everything it has at once, which can take long.</summary>
    public TimeSpan WatchLimit { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>After a failure the service is left alone for this long, unless the person asks to try again.</summary>
    public TimeSpan PauseAfterFailure { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>How much memory the watch data of all accounts may take together, see <see cref="WatchMemory"/>.</summary>
    public int WatchMemoryMegabytes { get; set; } = 200;
}

/// <summary>
/// Fetches data without keeping anybody waiting. Each fetch runs once, however many pages need it, and goes on when the
/// person leaves the page. When it ends, the person's open pages are told.
/// </summary>
/// <remarks>Works within one server process, which is how BodyStack runs.</remarks>
public sealed class BackgroundFetches(
    IServiceScopeFactory scopes,
    IHubContext<MonthHub, IMonthClient> hub,
    IHostApplicationLifetime app,
    IOptions<FetchOptions> options,
    TimeProvider clock,
    ILogger<BackgroundFetches> logger)
{
    /// <summary>Of one source for one account. Somebody who clicks through a month does not ask for all its days at once.</summary>
    public const int MaxRunning = 6;

    private readonly Lock _lock = new();

    /// <summary>In the order in which they were asked for.</summary>
    private readonly List<Fetch> _fetches = [];

    /// <summary>How long a failure is remembered after the service may be asked again.</summary>
    private static readonly TimeSpan RememberFailureFor = TimeSpan.FromDays(1);

    /// <summary>Until when each service is left alone.</summary>
    private readonly Dictionary<FetchKey, DateTimeOffset> _failedUntil = [];

    private sealed class Fetch(FetchKey key, Func<Task> run, Task result)
    {
        public FetchKey Key { get; } = key;
        public Func<Task> Run { get; } = run;
        public Task Result { get; } = result;
        public bool IsRunning { get; set; }
    }

    /// <summary>Starts a fetch, or joins the one that is on its way.</summary>
    /// <param name="fetch">Gets services of its own, because the request that started it may be over sooner.</param>
    /// <returns>Ends with the fetch. Nobody has to wait for it.</returns>
    public Task<T> Start<T>(FetchKey key, Func<IServiceProvider, CancellationToken, Task<T>> fetch)
    {
        lock (_lock)
        {
            if (_fetches.Find(f => f.Key == key) is { } same)
            {
                return (Task<T>)same.Result;
            }

            var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _fetches.Add(new Fetch(key, () => RunAsync(key, fetch, result), result.Task));
            RunWaiting(key);
            return result.Task;
        }
    }

    public UpdateState GetState(FetchKey key)
    {
        lock (_lock)
        {
            return _fetches.Exists(f => f.Key == key) ? UpdateState.Checking
                : _failedUntil.TryGetValue(key, out var until) && clock.GetUtcNow() < until ? UpdateState.Failed
                : UpdateState.Done;
        }
    }

    /// <summary>
    /// Whether the last attempt that ended was a failure. It stays so while the next one is running, so that a page does
    /// not change back and forth with every attempt.
    /// </summary>
    public bool HasFailed(FetchKey key)
    {
        lock (_lock)
        {
            return _failedUntil.ContainsKey(key);
        }
    }

    /// <summary>Lets the services be asked again right away.</summary>
    public void ForgetFailures(Guid accountId)
    {
        lock (_lock)
        {
            foreach (var key in _failedUntil.Keys.Where(key => key.AccountId == accountId).ToList())
            {
                _failedUntil[key] = clock.GetUtcNow();
            }
        }
    }

    public IReadOnlyList<Guid> GetAccountsFetching(DataSource source)
    {
        lock (_lock)
        {
            return _fetches.Where(f => f.Key.Source == source).Select(f => f.Key.AccountId).Distinct().ToList();
        }
    }

    /// <summary>The day opened last goes first, because that is the one the person is looking at.</summary>
    private void RunWaiting(FetchKey sibling)
    {
        var siblings = _fetches.Where(f => f.Key.AccountId == sibling.AccountId && f.Key.Source == sibling.Source).ToList();
        if (siblings.Count(f => f.IsRunning) < MaxRunning && siblings.FindLast(f => !f.IsRunning) is { } next)
        {
            next.IsRunning = true;
            _ = Task.Run(next.Run);
        }
    }

    private async Task RunAsync<T>(
        FetchKey key, Func<IServiceProvider, CancellationToken, Task<T>> fetch, TaskCompletionSource<T> result)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var fetched = await fetch(scope.ServiceProvider, app.ApplicationStopping);
            End(key, hasFailed: false);
            result.SetResult(fetched);
        }
        catch (Exception ex)
        {
            // A connection that is missing or expired says so itself, and asking again would not help.
            var hasFailed = ex is not ConnectionUnavailableException;
            if (hasFailed && !app.ApplicationStopping.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Fetching {Source} of {Date} failed", key.Source, key.Date);
            }

            End(key, hasFailed);
            result.SetException(ex);
            _ = result.Task.Exception; // Often nobody waits for it.
        }

        await TellAsync(key);
    }

    private void End(FetchKey key, bool hasFailed)
    {
        lock (_lock)
        {
            _fetches.RemoveAll(f => f.Key == key);

            var now = clock.GetUtcNow();
            foreach (var old in _failedUntil.Where(failed => failed.Key != key && failed.Value + RememberFailureFor <= now).Select(failed => failed.Key).ToList())
            {
                _failedUntil.Remove(old);
            }

            if (hasFailed)
            {
                _failedUntil[key] = now + options.Value.PauseAfterFailure;
            }
            else
            {
                _failedUntil.Remove(key);
            }

            RunWaiting(key);
        }
    }

    private async Task TellAsync(FetchKey key)
    {
        try
        {
            await hub.Clients.User(key.AccountId.ToString()).Fetched(new FetchEnded(key.Source, key.Date));
        }
        catch (Exception ex) when (!app.ApplicationStopping.IsCancellationRequested)
        {
            // Open pages also ask by themselves now and then.
            logger.LogWarning(ex, "Telling about fetched {Source} failed", key.Source);
        }
        catch (Exception)
        {
            // The server is going down, and so are the pages' connections.
        }
    }
}
