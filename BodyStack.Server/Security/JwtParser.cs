using System.IdentityModel.Tokens.Jwt;

namespace BodyStack.Server.Security;

public sealed class JwtParser
{
    /// <summary>When a token begins and stops to be good, as it says itself. Null when it does not say.</summary>
    public static (DateTimeOffset? From, DateTimeOffset Until)? FindLifetime(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        if (!handler.CanReadToken(token))
        {
            return null;
        }

        try
        {
            var payload = handler.ReadJwtToken(token).Payload;
            return payload.Expiration is { } until
                ? (payload.IssuedAt == DateTime.MinValue ? null : new DateTimeOffset(payload.IssuedAt), DateTimeOffset.FromUnixTimeSeconds(until))
                : null;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            return null;
        }
    }

    public string ExtractUserId(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new ArgumentException("Token is required.", nameof(token));
        }

        JwtSecurityToken jwt;
        try
        {
            jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        }
        catch (Exception ex)
        {
            throw new ArgumentException("Token is not a valid JWT.", nameof(token), ex);
        }

        var userId = jwt.Claims.FirstOrDefault(c => string.Equals(c.Type, "id", StringComparison.Ordinal))?.Value;

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new InvalidOperationException("JWT token does not contain required claim 'id'.");
        }

        return userId;
    }
}
