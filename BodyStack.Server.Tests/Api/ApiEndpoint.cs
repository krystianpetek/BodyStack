using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BodyStack.Server.Tests.Api;

/// <summary>An endpoint under /api, read from the app's own routing table so that tests cannot forget one.</summary>
internal sealed record ApiEndpoint(string Method, string Pattern, bool IsOpen)
{
    public string Url => FillIn(Pattern);

    public static List<ApiEndpoint> AllOf(BodyStackApi api)
        => api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/"))
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []).Select(method => new ApiEndpoint(
                method,
                e.RoutePattern.RawText!,
                e.Metadata.GetMetadata<IAllowAnonymous>() is not null)))
            .ToList();

    public static string FillIn(string pattern)
        => Regex.Replace(pattern.Replace("{date}", "2025-05-12").Replace("{month}", "2025-05").Replace("{race:guid}", Guid.Empty.ToString()).Replace("{planned}", "1"), "/$", "");

    public override string ToString() => $"{Method} {Pattern}";
}
