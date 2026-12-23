using System.Security.Claims;
using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Connections;

namespace BodyStack.Server.Api;

internal static class FirstVisit
{
    /// <summary>
    /// After a restart the watch data has to be read from the database, and Suunto may have something newer. Both start with
    /// the first thing a person does, whatever the page, and are on their way before they open a day.
    /// </summary>
    public static RouteGroupBuilder StartWatchOnFirstVisit(this RouteGroupBuilder group)
        => group.AddEndpointFilter(async (context, next) =>
        {
            var services = context.HttpContext.RequestServices;
            if (Guid.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                && services.GetRequiredService<WatchMemory>().IsFirstVisit(id)
                && await services.GetRequiredService<CurrentAccount>().FindAsync() is { IsDemo: false } account)
            {
                await services.GetRequiredService<SuuntoWatch>().ReadAsync(account, context.HttpContext.RequestAborted);
            }

            return await next(context);
        });
}
