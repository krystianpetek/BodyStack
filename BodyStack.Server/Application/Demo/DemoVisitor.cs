using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace BodyStack.Server.Application.Demo;

/// <summary>Tells the visitors of the demo apart. The id lives only in the visitor's sign-in cookie.</summary>
public static class DemoVisitor
{
    private const string ClaimType = "bodystack:demo-visitor";

    public static Claim NewClaim() => new(ClaimType, Guid.NewGuid().ToString());

    public static Claim? FindClaim(ClaimsPrincipal user) => user.FindFirst(ClaimType);

    /// <returns>Null when the user is not a visitor of the demo.</returns>
    public static string? FindId(ClaimsPrincipal user) => FindClaim(user)?.Value;

    /// <summary>Identity rebuilds the cookie from the account now and then, which would lose the visitor.</summary>
    public static Task KeepWhenRefreshing(SecurityStampRefreshingPrincipalContext context)
    {
        if (context.CurrentPrincipal is { } current && FindClaim(current) is { } visitor)
        {
            context.NewPrincipal?.Identities.First().AddClaim(visitor.Clone());
        }

        return Task.CompletedTask;
    }
}
