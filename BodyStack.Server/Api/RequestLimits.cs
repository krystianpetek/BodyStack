using System.Security.Claims;
using System.Threading.RateLimiting;
using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Limits;
using BodyStack.Server.Realtime;
using Microsoft.AspNetCore.RateLimiting;

namespace BodyStack.Server.Api;

/// <summary>
/// How much one address may ask for. An address can be a whole office, so the limits leave room for several people.
/// </summary>
public static class RequestLimits
{
    public const string SignIn = "sign-in";
    public const string LiveUpdates = "live-updates";

    /// <summary>Requests an address can make at once, after a quiet moment.</summary>
    public const int Burst = 600;

    private const int RequestsPerSecond = 20;
    private const int SignInsPerMinute = 10;

    /// <summary>Every open page of an account holds one connection, and the month and the connections page one more.</summary>
    public const int MaxLiveConnections = 50;

    public static void AddRequestLimits(this IServiceCollection services)
    {
        services.AddSingleton<ExportLimits>();
        services.AddSingleton<AnswerLimits>();
        services.AddSingleton<MonthLimits>();
        services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                IsStaticFile(http.Request.Path)
                    ? RateLimitPartition.GetNoLimiter("static files")
                    : RateLimitPartition.GetTokenBucketLimiter(ClientAddress.Of(http), _ => new()
                    {
                        TokenLimit = Burst,
                        TokensPerPeriod = RequestsPerSecond,
                        ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                    }));

            options.AddPolicy(SignIn, http => RateLimitPartition.GetFixedWindowLimiter(
                ClientAddress.Of(http), _ => new() { PermitLimit = SignInsPerMinute, Window = TimeSpan.FromMinutes(1) }));

            // A connection is one long request, so this counts the open ones.
            options.AddPolicy(LiveUpdates, http => RateLimitPartition.GetConcurrencyLimiter(
                ClientAddress.Of(http), _ => new() { PermitLimit = MaxLiveConnections }));

            options.OnRejected = (context, _) => throw context.Lease.ToException(
                context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == SignIn
                    ? SignInLimits.ErrorCode
                    : "too_many_requests");
        });
    }

    /// <summary>Lets only a few exports run at once, because each reads many days.</summary>
    public static RouteHandlerBuilder LimitExports(this RouteHandlerBuilder endpoint) => endpoint.LimitRunning<ExportLimits>();

    /// <summary>Lets only a few checks and race plans run at once, because each reads up to a year.</summary>
    public static RouteHandlerBuilder LimitAnswers(this RouteHandlerBuilder endpoint) => endpoint.LimitRunning<AnswerLimits>();

    /// <summary>Lets only a few months be read at once, because many of them together would use up the memory.</summary>
    public static RouteHandlerBuilder LimitMonths(this RouteHandlerBuilder endpoint) => endpoint.LimitRunning<MonthLimits>();

    private static RouteHandlerBuilder LimitRunning<TLimits>(this RouteHandlerBuilder endpoint)
        where TLimits : RunningLimits
        => endpoint.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            using var slot = await http.RequestServices.GetRequiredService<TLimits>().WaitAsync(
                http.User.FindFirstValue(ClaimTypes.NameIdentifier)!, ClientAddress.Of(http), http.RequestAborted);
            return await next(context);
        });

    private static bool IsStaticFile(PathString path)
        => !path.StartsWithSegments("/api") && !path.StartsWithSegments(MonthHub.Path);
}
