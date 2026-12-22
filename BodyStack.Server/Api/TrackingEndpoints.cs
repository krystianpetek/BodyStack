using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Tracking;

namespace BodyStack.Server.Api;

/// <summary>Meals, activity and sleep side by side, as JSON or (with format=csv) as a spreadsheet.</summary>
public static class TrackingEndpoints
{
    public static void MapTrackingEndpoints(this IEndpointRouteBuilder api)
    {
        var tracking = api.MapGroup("/tracking");

        tracking.MapGet("/export", async (
            RouteDate? from,
            RouteDate? to,
            string? format,
            CurrentAccount current,
            GenerateDailyTrackingExportUseCase export,
            TimeProvider clock,
            CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var range = DateRange.Create(from, to, clock, account, defaultDays: 14);
            var entries = await export.ExecuteAsync(account, range.From, range.To, cancellationToken);
            return IsCsv(format)
                ? DayEndpoints.Csv(DailyTrackingCsvBuilder.BuildCsv(entries), "bodystack-tracking.csv")
                : Results.Ok(entries);
        }).LimitExports();

        tracking.MapGet("/export-weekly", async (
            RouteDate? from,
            RouteDate? to,
            string? format,
            CurrentAccount current,
            GenerateWeeklyTrackingExportUseCase export,
            TimeProvider clock,
            CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var range = DateRange.Create(from, to, clock, account, defaultDays: 8 * 7);
            var entries = await export.ExecuteAsync(account, range.From, range.To, cancellationToken);
            return IsCsv(format)
                ? DayEndpoints.Csv(WeeklyTrackingCsvBuilder.BuildCsv(entries), "bodystack-tracking-weekly.csv")
                : Results.Ok(entries);
        }).LimitExports();
    }

    private static bool IsCsv(string? format) => string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase);
}
