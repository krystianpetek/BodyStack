namespace BodyStack.Server.Realtime;

public static class OwnOriginOnly
{
    /// <summary>
    /// Refuses live updates to pages of other sites. Browsers let any page open a WebSocket and only tell the server
    /// where it came from.
    /// </summary>
    public static void UseOwnOriginOnly(this IApplicationBuilder app, string path) => app.Use((http, next) =>
    {
        if (http.Request.Path.StartsWithSegments(path)
            && http.Request.Headers.Origin is [var origin, ..]
            && !string.Equals(origin, $"{http.Request.Scheme}://{http.Request.Host}", StringComparison.OrdinalIgnoreCase))
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        return next(http);
    });
}
