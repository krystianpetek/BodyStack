using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Races;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Races;
using Microsoft.AspNetCore.Mvc;

namespace BodyStack.Server.Api;

public static class RaceEndpoints
{
    private const int MaxRaceBytes = 16 * 1024;
    private const int MaxPlanBytes = 1024;

    /// <param name="Heights">As answered for a GPX file. Without them, the ascent is needed.</param>
    /// <param name="PlannedId">The race in intervals.icu that this one was started from.</param>
    public sealed record AddRaceRequest(
        string? Name, DateOnly? Date, double? DistanceMeters, double? AscentMeters, IReadOnlyList<double>? Heights, string? PlannedId = null);

    /// <param name="RaceId">Null when it is none of the person's races.</param>
    public sealed record SetPlannedRaceRequest(Guid? RaceId);

    public sealed record SetPlanRequest(int? Seconds, int? CarbohydrateDayBefore, int? Gels, int? GelGrams);

    public sealed record RaceAddedResponse(Guid Id);

    public static void MapRaceEndpoints(this IEndpointRouteBuilder api)
    {
        var races = api.MapGroup("/races");

        races.MapGet("/", async (CurrentAccount current, RaceStore store, CancellationToken cancellationToken) =>
            (await store.GetAllAsync(await current.GetAsync(), cancellationToken)).Select(RaceView.From));

        races.MapGet("/planned", async (CurrentAccount current, PlannedRaces planned, CancellationToken cancellationToken) =>
            await planned.GetAsync(await current.GetAsync(), cancellationToken));

        races.MapPut("/planned/{planned}/race", async (
            string planned, SetPlannedRaceRequest request, CurrentAccount current, PlannedRaces store, CancellationToken cancellationToken) =>
        {
            await store.SetRaceAsync((await current.GetAsync()).Id, planned, request.RaceId, cancellationToken);
            return Results.NoContent();
        }).WithMetadata(new RequestSizeLimitAttribute(MaxPlanBytes));

        races.MapPost("/planned/{planned}/use-date", async (
            string planned, CurrentAccount current, PlannedRaces store, CancellationToken cancellationToken) =>
        {
            await store.UseDateAsync((await current.GetAsync()).Id, planned, cancellationToken);
            return Results.NoContent();
        });

        // Only calculates, so visitors of the demo can try out whatever they like.
        races.MapGet("/plan", async (
            Guid? race, int? seconds, int? carbohydrate, int? gels, int? gelGrams,
            CurrentAccount current, IntervalsData intervals, RacePlanner planner, CancellationToken cancellationToken) =>
        {
            if (!new RacePlan(seconds ?? 3600, carbohydrate ?? 0, gels ?? 0, gelGrams ?? RacePlan.DefaultGelGrams).IsSensible)
            {
                throw new BadHttpRequestException("The plan makes no sense.");
            }

            var account = await current.GetAsync();
            var tried = new TriedPlan(seconds, carbohydrate, gels, gelGrams);

            // Once when the plan is opened, and not for every move of a slider.
            var weight = tried == new TriedPlan(null, null, null, null)
                ? await intervals.StartRefreshWhenDueAsync(account, cancellationToken)
                : UpdateState.Done;
            var plan = await planner.PlanAsync(account, race, tried, cancellationToken);
            return plan is null ? null : plan with { Updates = plan.Updates.With(DataSource.Intervals, weight) };
        }).LimitAnswers();

        // Reads the profile out of a file and keeps nothing. The body is read here and not by the framework, so that the
        // demo is refused before anything is read.
        races.MapPost("/route", async (HttpRequest request, CancellationToken cancellationToken) =>
        {
            if (request.ContentLength > GpxReader.MaxBytes)
            {
                throw new GpxRefusedException(GpxRefusedException.TooLarge);
            }

            return RouteView.From(await GpxReader.ReadAsync(request.Body, cancellationToken));
        }).Accepts<string>("application/gpx+xml").WithMetadata(new RequestSizeLimitAttribute(GpxReader.MaxBytes + 1024));

        races.MapPost("/", async (
            AddRaceRequest request, CurrentAccount current, RaceStore store, PlannedRaces planned, CancellationToken cancellationToken) =>
        {
            var name = request.Name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > Race.MaxNameLength || name.Any(char.IsControl)
                || request.Date is not { } date || !RouteDate.IsSensible(date.Year)
                || FindRoute(request) is not { } route)
            {
                throw new BadHttpRequestException("A race needs a name, a date and a sensible route.");
            }

            var race = new Race
            {
                AccountId = (await current.GetAsync()).Id,
                Id = Guid.NewGuid(),
                Name = name,
                Date = date,
                DistanceMeters = route.DistanceMeters,
                AscentMeters = route.AscentMeters,
                Heights = route.Heights?.ToArray(),
            };
            await store.AddAsync(race, cancellationToken);
            if (request.PlannedId is { } plannedId)
            {
                try
                {
                    await planned.SetRaceAsync(race.AccountId, plannedId, race.Id, cancellationToken);
                }
                catch (RaceNotFoundException)
                {
                    // It has just been deleted in intervals.icu. The person's own race is there all the same.
                }
            }

            return new RaceAddedResponse(race.Id);
        }).WithMetadata(new RequestSizeLimitAttribute(MaxRaceBytes));

        races.MapPut("/{race:guid}/plan", async (
            Guid race, SetPlanRequest request, CurrentAccount current, RaceStore store, CancellationToken cancellationToken) =>
        {
            if (request is not { Seconds: { } seconds, CarbohydrateDayBefore: { } carbohydrate, Gels: { } gels, GelGrams: { } gelGrams }
                || new RacePlan(seconds, carbohydrate, gels, gelGrams) is not { IsSensible: true } plan)
            {
                throw new BadHttpRequestException("The plan makes no sense.");
            }

            await store.SetPlanAsync((await current.GetAsync()).Id, race, plan, cancellationToken);
            return Results.NoContent();
        }).WithMetadata(new RequestSizeLimitAttribute(MaxPlanBytes));

        races.MapDelete("/{race:guid}", async (
            Guid race, CurrentAccount current, RaceStore store, CancellationToken cancellationToken) =>
        {
            await store.DeleteAsync((await current.GetAsync()).Id, race, cancellationToken);
            return Results.NoContent();
        });
    }

    private static RaceRoute? FindRoute(AddRaceRequest request)
        => request.DistanceMeters is not { } distance ? null
            : request.Heights is { } heights ? RaceRoute.FromHeights(distance, heights)
            : request.AscentMeters is { } ascent ? RaceRoute.FromTotals(distance, ascent)
            : null;
}
