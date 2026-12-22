using Microsoft.Net.Http.Headers;

namespace BodyStack.Server.Api;

public static class SecurityHeaders
{
    /// <summary>
    /// The client loads everything from its own address and has no inline scripts or styles. Styles that React sets
    /// from code are not affected.
    /// </summary>
    private const string ContentSecurityPolicy =
        "default-src 'self'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'; object-src 'none'";

    /// <summary>Adds the headers to every response, and keeps answers of the API out of every cache.</summary>
    public static void UseSecurityHeaders(this IApplicationBuilder app) => app.Use((http, next) =>
    {
        // Set at the last moment, because handling an error clears the headers set before it.
        http.Response.OnStarting(() =>
        {
            var headers = http.Response.Headers;
            headers.ContentSecurityPolicy = ContentSecurityPolicy;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "same-origin";
            if (http.Request.Path.StartsWithSegments("/api"))
            {
                headers[HeaderNames.CacheControl] = "no-store";
            }

            return Task.CompletedTask;
        });

        return next(http);
    });
}
