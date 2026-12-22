using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Api;

/// <summary>Watch data behind the current Suunto page. Without a range, the last 30 days are returned.</summary>
public static class SuuntoEndpoints
{
    public sealed record ActivityDayResponse(
        DateOnly Date, int Steps, double EnergyConsumption, double? AvgHr, double? AvgHrv, int Samples);

    public sealed record SleepDayResponse(
        DateOnly Date, int TotalSleepSeconds, int NightSleepSeconds, int NapSleepSeconds, int SleepSessionsCount, int NapSessionsCount);

    /// <param name="Calories">As shown on the watch, including resting energy.</param>
    public sealed record WorkoutResponse(
        string Id,
        string Type,
        DateTimeOffset StartTime,
        double TotalTimeSeconds,
        double? Calories,
        double? TotalDistance,
        double? TotalAscent,
        double? TotalDescent,
        double? AvgHeartRate,
        double? MaxHeartRate,
        IReadOnlyList<HeartRateZone> HeartRateZones);

    public static void MapSuuntoEndpoints(this IEndpointRouteBuilder api)
    {
        var suunto = api.MapGroup("/suunto");

        suunto.MapGet("/activity", async (
            RouteDate? from, RouteDate? to, CurrentAccount current, SuuntoWatch watch, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var range = DateRange.Create(from, to, clock, account);
            var data = await watch.GetDataAsync(account, cancellationToken);

            return data.Activity
                .GroupBy(sample => DayCalendar.DateOf(sample.Start, account.GetTimeZone()))
                .Where(day => range.Contains(day.Key))
                .OrderBy(day => day.Key)
                .Select(day => new ActivityDayResponse(
                    day.Key,
                    day.Sum(s => s.Steps),
                    day.Sum(s => s.Kilocalories),
                    day.Average(s => s.HeartRate),
                    day.Average(s => s.HeartRateVariability),
                    day.Count()))
                .ToList();
        });

        suunto.MapGet("/sleep", async (
            RouteDate? from, RouteDate? to, CurrentAccount current, SuuntoWatch watch, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var range = DateRange.Create(from, to, clock, account);
            var data = await watch.GetDataAsync(account, cancellationToken);

            return data.Sleep
                .GroupBy(session => DayCalendar.DateOf(session.End, account.GetTimeZone()))
                .Where(day => range.Contains(day.Key))
                .OrderBy(day => day.Key)
                .Select(day => (Date: day.Key, Totals: SleepTotals.For(day.Key, account.GetTimeZone(), day)!))
                .Select(day => new SleepDayResponse(
                    day.Date,
                    day.Totals.Seconds,
                    day.Totals.NightSeconds,
                    day.Totals.NapSeconds,
                    day.Totals.NightCount,
                    day.Totals.NapCount))
                .ToList();
        });

        suunto.MapGet("/workouts", async (
            RouteDate? from, RouteDate? to, CurrentAccount current, SuuntoWatch watch, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var range = DateRange.Create(from, to, clock, account);
            var data = await watch.GetDataAsync(account, cancellationToken);
            return FilterByDateRange(data.Workouts, account.GetTimeZone(), range.From, range.To)
                .Select(w => new WorkoutResponse(
                    w.Id,
                    w.Type,
                    TimeZoneInfo.ConvertTime(w.Start, account.GetTimeZone()),
                    w.Duration.TotalSeconds,
                    w.Kilocalories,
                    w.DistanceMeters,
                    w.AscentMeters,
                    w.DescentMeters,
                    w.AverageHeartRate,
                    w.MaxHeartRate,
                    w.HeartRateZones))
                .ToList();
        });
    }

    /// <summary>Workouts that start within the range, newest first.</summary>
    internal static IReadOnlyList<Workout> FilterByDateRange(
        IEnumerable<Workout> workouts, TimeZoneInfo timeZone, DateOnly from, DateOnly to)
        => workouts
            .Where(w => DayCalendar.DateOf(w.Start, timeZone) is var date && date >= from && date <= to)
            .OrderByDescending(w => w.Start)
            .ToList();
}
