using System.Threading.RateLimiting;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Application.Limits;

/// <summary>
/// Lets only a few requests that read many days run at once. The others wait, up to a point. The demo is one account, so
/// its visitors never keep a real account waiting, and one address cannot take all the places of the demo.
/// </summary>
/// <param name="maxWaiting">Of one address.</param>
/// <param name="maxWaitingPerAccount">Of all addresses together.</param>
public abstract class RunningLimits(string errorCode, int maxWaiting, int maxWaitingPerAccount) : IDisposable
{
    public const int MaxRunningPerAccount = 4;
    public const int MaxRunningPerAddress = 2;

    private readonly PartitionedRateLimiter<(string AccountId, string Address)> _limiter = PartitionedRateLimiter.CreateChained(
        CreateLimiter(request => $"{request.AccountId} {request.Address}", MaxRunningPerAddress, maxWaiting),
        CreateLimiter(request => request.AccountId, MaxRunningPerAccount, maxWaitingPerAccount));

    /// <summary>Waits for a free place. Dispose the result when the work is done.</summary>
    /// <exception cref="LimitReachedException">Too many requests are waiting already.</exception>
    public async Task<IDisposable> WaitAsync(string accountId, string address, CancellationToken cancellationToken)
        => (await _limiter.AcquireAsync((accountId, address), cancellationToken: cancellationToken)).Require(errorCode);

    public void Dispose() => _limiter.Dispose();

    private static PartitionedRateLimiter<(string AccountId, string Address)> CreateLimiter(
        Func<(string AccountId, string Address), string> keyOf, int maxRunning, int maxWaiting)
        => PartitionedRateLimiter.Create<(string AccountId, string Address), string>(request =>
            RateLimitPartition.GetConcurrencyLimiter(
                keyOf(request), _ => new() { PermitLimit = maxRunning, QueueLimit = maxWaiting }));
}

/// <summary>For exports, which take long, so few may wait.</summary>
public sealed class ExportLimits() : RunningLimits(ErrorCode, MaxWaiting, MaxWaiting)
{
    public const string ErrorCode = "exports_busy";
    public const int MaxWaiting = 8;
}

/// <summary>
/// For checks and race plans. The demo has most of these answers ready, so a place is free again after a few
/// milliseconds. Many may therefore wait, and nobody who only looks around is turned away.
/// </summary>
public sealed class AnswerLimits() : RunningLimits(ErrorCode, MaxWaiting, MaxWaitingPerAccount)
{
    public const string ErrorCode = "too_many_requests";
    public const int MaxWaiting = 100;
    public const int MaxWaitingPerAccount = 2000;
}

/// <summary>
/// For pages of months. Each is ready within milliseconds, so many may wait. They have places of their own, so a slow
/// check never holds up a month.
/// </summary>
public sealed class MonthLimits() : RunningLimits(ErrorCode, MaxWaiting, MaxWaitingPerAccount)
{
    public const string ErrorCode = "too_many_requests";
    public const int MaxWaiting = 100;
    public const int MaxWaitingPerAccount = 2000;
}
