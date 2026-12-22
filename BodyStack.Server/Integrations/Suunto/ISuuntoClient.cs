using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Integrations.Suunto;

/// <remarks>
/// Every method returns the whole history, because Suunto cannot export a part of it. Every method throws
/// <see cref="ServiceUnauthorizedException"/> when Suunto rejects the token, and
/// <see cref="ServiceUnavailableException"/> when Suunto cannot be used right now.
/// </remarks>
public interface ISuuntoClient
{
    Task<IReadOnlyList<ActivitySample>> GetActivityAsync(string token, CancellationToken cancellationToken);

    Task<IReadOnlyList<Workout>> GetWorkoutsAsync(string token, CancellationToken cancellationToken);

    Task<IReadOnlyList<SleepSession>> GetSleepAsync(string token, CancellationToken cancellationToken);

    Task<BodyProfile> GetProfileAsync(string token, CancellationToken cancellationToken);
}
