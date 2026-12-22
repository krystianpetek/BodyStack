using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

namespace BodyStack.Server.Api;

public static class DemoEndpoints
{
    private sealed record AllowedInDemo;

    public static void MapDemoEndpoints(this IEndpointRouteBuilder api)
    {
        // Signs the visitor in to the demo account. Opening it again keeps the visitor who they were.
        api.MapPost("/demo", async (
            HttpContext http,
            IAntiforgery antiforgery,
            DemoAccount demo,
            SignInManager<Account> signIn,
            CancellationToken cancellationToken) =>
        {
            var visitor = DemoVisitor.FindClaim(http.User) ?? DemoVisitor.NewClaim();
            await signIn.SignInWithClaimsAsync(await demo.GetAsync(cancellationToken), isPersistent: false, [visitor]);

            Csrf.SendToken(http, antiforgery);
            return Results.NoContent();
        }).AllowAnonymous().AllowInDemo();
    }

    /// <summary>Lets visitors of the demo use an endpoint that changes something.</summary>
    public static RouteHandlerBuilder AllowInDemo(this RouteHandlerBuilder endpoint)
        => endpoint.WithMetadata(new AllowedInDemo());

    /// <summary>
    /// In the demo, refuses everything but reading unless the endpoint allows it, and makes sure there is something
    /// up to date to read.
    /// </summary>
    public static RouteGroupBuilder ProtectDemo(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (await http.RequestServices.GetRequiredService<CurrentAccount>().FindAsync() is { IsDemo: true })
            {
                if (!HttpMethods.IsGet(http.Request.Method)
                    && !HttpMethods.IsHead(http.Request.Method)
                    && http.GetEndpoint()?.Metadata.GetMetadata<AllowedInDemo>() is null)
                {
                    throw new DemoReadOnlyException();
                }

                await http.RequestServices.GetRequiredService<DemoMeals>().BringUpToDateAsync(http.RequestAborted);
            }

            return await next(context);
        });

        return group;
    }
}
