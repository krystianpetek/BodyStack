using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Domain.Days;

namespace BodyStack.Server.Api;

public static class YearEndpoints
{
    public static void MapYearEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/year", async (
            int? year, CurrentAccount current, YearReader years, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            if (year is { } chosen
                && (!RouteDate.IsSensible(chosen) || chosen > DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone()).Year))
            {
                throw new BadHttpRequestException("There is no such year to show.");
            }

            return await years.ReadAsync(account, year, cancellationToken);
        });
    }
}
