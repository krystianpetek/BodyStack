using System.Threading.RateLimiting;
using BodyStack.Server.Application.Limits;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Application.Accounts;

/// <summary>
/// Slows down guessing the password of one account. They count by the email that was typed in, so an email without an
/// account behaves the same, and no account is ever locked.
/// </summary>
public sealed class SignInLimits : IDisposable
{
    public const string ErrorCode = "too_many_attempts";

    public const int MaxPerAddress = 10;

    /// <summary>Attempts every address has for itself, however many others have made.</summary>
    public const int OwnAttempts = 3;

    /// <summary>What all addresses together have after their own attempts.</summary>
    public const int SharedAttempts = 30;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly PartitionedRateLimiter<(string Email, string Address)> _perAddress =
        CreateLimiter<(string, string)>(MaxPerAddress);

    private readonly PartitionedRateLimiter<(string Email, string Address)> _own =
        CreateLimiter<(string, string)>(OwnAttempts);

    private readonly PartitionedRateLimiter<string> _shared = CreateLimiter<string>(SharedAttempts);

    /// <exception cref="LimitReachedException">There were too many attempts for this email.</exception>
    public void CountAttempt(string email, string address)
    {
        _perAddress.AttemptAcquire((email, address)).Require(ErrorCode);
        if (!_own.AttemptAcquire((email, address)).IsAcquired)
        {
            _shared.AttemptAcquire(email).Require(ErrorCode);
        }
    }

    public void Dispose()
    {
        _perAddress.Dispose();
        _own.Dispose();
        _shared.Dispose();
    }

    private static PartitionedRateLimiter<TKey> CreateLimiter<TKey>(int attempts) where TKey : notnull
        => PartitionedRateLimiter.Create<TKey, TKey>(key => RateLimitPartition.GetFixedWindowLimiter(
            key, _ => new() { PermitLimit = attempts, Window = Window }));
}
