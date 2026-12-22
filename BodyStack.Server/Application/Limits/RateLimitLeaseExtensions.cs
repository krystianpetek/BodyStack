using System.Threading.RateLimiting;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Application.Limits;

public static class RateLimitLeaseExtensions
{
    // A limit on things running at once cannot tell when one of them ends.
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(5);

    /// <param name="taken">Leases that are given back when this one was refused.</param>
    /// <exception cref="LimitReachedException">The lease was refused.</exception>
    public static RateLimitLease Require(this RateLimitLease lease, string errorCode, params RateLimitLease[] taken)
    {
        if (lease.IsAcquired)
        {
            return lease;
        }

        foreach (var other in taken)
        {
            other.Dispose();
        }

        throw lease.ToException(errorCode);
    }

    public static LimitReachedException ToException(this RateLimitLease lease, string errorCode)
        => new(errorCode, lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : DefaultRetryAfter);
}
