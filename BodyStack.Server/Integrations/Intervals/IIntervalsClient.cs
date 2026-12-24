using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Intervals;

namespace BodyStack.Server.Integrations.Intervals;

/// <remarks>
/// Only reads. Throws <see cref="ServiceUnauthorizedException"/> when intervals.icu rejects the key,
/// <see cref="LimitReachedException"/> when it asks to wait, and <see cref="ServiceUnavailableException"/> when it cannot
/// be used right now.
/// </remarks>
public interface IIntervalsClient
{
    /// <summary>Weight, eaten energy, sleep and heart rate. Days without a record are left out.</summary>
    Task<IReadOnlyList<IntervalsWellness>> GetWellnessAsync(string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>Workouts without their routes. Whoever stores them fills in the account and the date.</summary>
    Task<IReadOnlyList<IntervalsWorkout>> GetWorkoutsAsync(string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>Races in the calendar that may be runs.</summary>
    Task<IReadOnlyList<PlannedRace>> GetRacesAsync(string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
