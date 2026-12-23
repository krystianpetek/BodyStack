using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Realtime;

namespace BodyStack.Server.Api;

public static class DayEndpoints
{
    public static void MapDayEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/days/{date}", async (
            RouteDate date, bool? following, CurrentAccount current, DayReader days, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var reading = await days.ReadDayAsync(account, date.Value, following ?? false, cancellationToken);
            return DayView.From(reading, clock.GetUtcNow(), account.GetTimeZone());
        });

        api.MapGet("/days/{date}/export.csv", async (
            RouteDate date, CurrentAccount current, FitatuMeals fitatu, CancellationToken cancellationToken) =>
        {
            var meals = await fitatu.FetchDayAsync(await current.GetAsync(), date.Value, cancellationToken);
            return Csv(MealsCsv.Build([(date.Value, meals)]), $"bodystack-meals-{date.Value:yyyy-MM-dd}.csv");
        }).LimitExports();

        api.MapGet("/months/{month}", async (
            RouteMonth month, CurrentAccount current, DayReader days, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var (range, _, updates) = await days.ReadRangeAsync(account, month.Value.FirstDay, month.Value.LastDay, cancellationToken);
            return MonthView.From(month.Value, range, updates);
        }).LimitMonths();

        api.MapPost("/months/{month}/recalculate", async (
            RouteMonth month,
            HttpContext http,
            CurrentAccount current,
            ConnectionStore connections,
            MonthRecalculationQueue queue,
            DemoRecalculationQueue demoQueue,
            CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();

            // Say so right away when there is nothing to recalculate from.
            await connections.GetCredentialsAsync(account.Id, ConnectionService.Fitatu, cancellationToken);

            var job = new MonthRecalculation(account.Id, month.Value, ListenerIdProvider.GetListenerId(http.User)!);
            if (account.IsDemo)
            {
                demoQueue.Enqueue(job, ClientAddress.Of(http));
            }
            else
            {
                queue.Enqueue(job);
            }

            return Results.Accepted();
        }).AllowInDemo();

        api.MapGet("/months/{month}/export.csv", async (
            RouteMonth month, CurrentAccount current, FitatuMeals fitatu, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var today = DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());
            var days = month.Value.Days().Where(date => date <= today).ToList();
            var stored = await fitatu.GetStoredAsync(account.Id, month.Value.FirstDay, month.Value.LastDay, cancellationToken);

            var missing = days
                .Where(date => stored.GetValueOrDefault(date) is not { Status: EatenDayStatus.Ready })
                .ToList();
            if (missing.Count > 0)
            {
                throw new MonthExportIncompleteException(month.Value, missing);
            }

            var csv = MealsCsv.Build(days.Select(date => (date, stored[date].Meals!)));
            return Csv(csv, $"bodystack-meals-{month.Value}.csv");
        }).LimitExports();
    }

    internal static IResult Csv(string content, string fileName)
        => Results.File(System.Text.Encoding.UTF8.GetBytes(content), "text/csv; charset=utf-8", fileName);
}
