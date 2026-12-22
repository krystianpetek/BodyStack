using System.Security.Claims;
using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Realtime;

namespace BodyStack.Server.Api;

public static class DayEndpoints
{
    public sealed record MonthMealsResponse(IReadOnlyList<DayMealsResponse> Days);

    public sealed record DayMealsResponse(DateOnly Date, EatenDayStatus Status, Nutrients? Totals);

    public static void MapDayEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/days/{date}", async (
            RouteDate date, CurrentAccount current, DayReader days, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var (day, watch) = await days.ReadDayAsync(account, date.Value, cancellationToken);
            return DayView.From(day, watch, clock.GetUtcNow(), account.GetTimeZone());
        });

        api.MapGet("/days/{date}/export.csv", async (
            RouteDate date, CurrentAccount current, FitatuMeals fitatu, CancellationToken cancellationToken) =>
        {
            var meals = await fitatu.FetchDayAsync(await current.GetAsync(), date.Value, cancellationToken);
            return Csv(MealsCsv.Build([(date.Value, meals)]), $"bodystack-meals-{date.Value:yyyy-MM-dd}.csv");
        });

        api.MapGet("/months/{month}", async (
            RouteMonth month, CurrentAccount current, DayReader days, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var (range, _) = await days.ReadRangeAsync(account, month.Value.FirstDay, month.Value.LastDay, cancellationToken);
            return MonthView.From(month.Value, range);
        });

        // How fetching each day went, with the nutrients of the days that were fetched.
        api.MapGet("/months/{month}/meals", async (
            RouteMonth month, CurrentAccount current, FitatuMeals fitatu, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var stored = await fitatu.GetStoredAsync(account.Id, month.Value.FirstDay, month.Value.LastDay, cancellationToken);
            return new MonthMealsResponse(stored.Values
                .OrderBy(day => day.Date)
                .Select(day => new DayMealsResponse(
                    day.Date,
                    day.Status,
                    day.Meals is null ? null : Nutrients.Sum(day.Meals.Select(meal => meal.GetTotals()))))
                .ToList());
        });

        api.MapPost("/months/{month}/recalculate", async (
            RouteMonth month,
            ClaimsPrincipal user,
            CurrentAccount current,
            ConnectionStore connections,
            MonthRecalculationQueue queue,
            DemoRecalculationQueue demoQueue,
            CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();

            // Say so right away when there is nothing to recalculate from.
            await connections.GetCredentialsAsync(account.Id, ConnectionService.Fitatu, cancellationToken);

            var job = new MonthRecalculation(account.Id, month.Value, ListenerIdProvider.GetListenerId(user)!);
            if (account.IsDemo)
            {
                demoQueue.Enqueue(job);
            }
            else
            {
                queue.Enqueue(job);
            }

            return Results.Accepted();
        }).AllowInDemo();

        api.MapGet("/months/{month}/export.csv", async (
            RouteMonth month, CurrentAccount current, FitatuMeals fitatu, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var stored = await fitatu.GetStoredAsync(account.Id, month.Value.FirstDay, month.Value.LastDay, cancellationToken);

            var missing = month.Value.Days()
                .Where(date => stored.GetValueOrDefault(date) is not { Status: EatenDayStatus.Ready })
                .ToList();
            if (missing.Count > 0)
            {
                throw new MonthExportIncompleteException(month.Value, missing);
            }

            var csv = MealsCsv.Build(month.Value.Days().Select(date => (date, stored[date].Meals!)));
            return Csv(csv, $"bodystack-meals-{month.Value}.csv");
        });
    }

    internal static IResult Csv(string content, string fileName)
        => Results.File(System.Text.Encoding.UTF8.GetBytes(content), "text/csv; charset=utf-8", fileName);
}
