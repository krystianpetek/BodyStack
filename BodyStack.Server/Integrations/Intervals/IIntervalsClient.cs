using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Integrations.Intervals;

/// <remarks>
/// Only reads, and only weights. Throws <see cref="ServiceUnauthorizedException"/> when intervals.icu rejects the key,
/// <see cref="LimitReachedException"/> when it asks to wait, and <see cref="ServiceUnavailableException"/> when it cannot
/// be used right now.
/// </remarks>
public interface IIntervalsClient
{
    /// <returns>Measured weights in kilograms. Days without a measurement are left out.</returns>
    Task<IReadOnlyDictionary<DateOnly, decimal>> GetWeightsAsync(
        string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
