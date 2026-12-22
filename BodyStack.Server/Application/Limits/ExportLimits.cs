using System.Threading.RateLimiting;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Application.Limits;

/// <summary>
/// Exports wait for each other, up to a point. The demo is one account, so its visitors never keep a real account
/// waiting, and one address cannot take all the places of the demo.
/// </summary>
public sealed class ExportLimits : IDisposable
{
    public const string ErrorCode = "exports_busy";
    public const int MaxRunningPerAccount = 4;
    public const int MaxRunningPerAddress = 2;
    public const int MaxWaiting = 8;

    private readonly PartitionedRateLimiter<(string AccountId, string Address)> _limiter = PartitionedRateLimiter.CreateChained(
        CreateLimiter(export => $"{export.AccountId} {export.Address}", MaxRunningPerAddress),
        CreateLimiter(export => export.AccountId, MaxRunningPerAccount));

    /// <summary>Waits for a free place. Dispose the result when the export is done.</summary>
    /// <exception cref="LimitReachedException">Too many exports are waiting already.</exception>
    public async Task<IDisposable> WaitAsync(string accountId, string address, CancellationToken cancellationToken)
        => (await _limiter.AcquireAsync((accountId, address), cancellationToken: cancellationToken)).Require(ErrorCode);

    public void Dispose() => _limiter.Dispose();

    private static PartitionedRateLimiter<(string AccountId, string Address)> CreateLimiter(
        Func<(string AccountId, string Address), string> keyOf, int maxRunning)
        => PartitionedRateLimiter.Create<(string AccountId, string Address), string>(export =>
            RateLimitPartition.GetConcurrencyLimiter(
                keyOf(export), _ => new() { PermitLimit = maxRunning, QueueLimit = MaxWaiting }));
}
