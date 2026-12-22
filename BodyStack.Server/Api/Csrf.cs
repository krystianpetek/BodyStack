using Microsoft.AspNetCore.Antiforgery;

namespace BodyStack.Server.Api;

/// <summary>
/// Protects state-changing requests. The client copies the readable XSRF-TOKEN cookie into the X-XSRF-TOKEN header,
/// which another site cannot do.
/// </summary>
public static class Csrf
{
    public const string CookieName = "XSRF-TOKEN";
    public const string HeaderName = "X-XSRF-TOKEN";

    /// <summary>Gives the client a token for whoever is signed in now. Call it again after signing in or out.</summary>
    public static void SendToken(HttpContext http, IAntiforgery antiforgery)
        => http.Response.Cookies.Append(
            CookieName,
            antiforgery.GetAndStoreTokens(http).RequestToken!,
            new CookieOptions { HttpOnly = false, Secure = true, SameSite = SameSiteMode.Strict });

    public static RouteGroupBuilder RequireCsrfToken(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (!HttpMethods.IsGet(http.Request.Method) && !HttpMethods.IsHead(http.Request.Method))
            {
                await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
            }

            return await next(context);
        });

        return group;
    }
}
