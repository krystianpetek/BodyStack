using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Meals;

namespace BodyStack.Server.Integrations.Fitatu;

public sealed record FitatuLogin(string UserId, string Token, string RefreshToken);

/// <remarks>
/// Every method throws <see cref="ServiceUnauthorizedException"/> when Fitatu rejects the password or token, and
/// <see cref="ServiceUnavailableException"/> when Fitatu cannot be used right now.
/// </remarks>
public interface IFitatuClient
{
    Task<FitatuLogin> LoginAsync(string username, string password, CancellationToken cancellationToken);

    Task<FitatuLogin> RefreshTokenAsync(string userId, string refreshToken, CancellationToken cancellationToken);

    /// <summary>Everything entered for a day, whether or not it is marked as eaten.</summary>
    Task<IReadOnlyList<Meal>> GetMealsAsync(string userId, DateOnly date, string token, CancellationToken cancellationToken);
}
