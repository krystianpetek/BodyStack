using System.Text;
using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Weights;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Weights;
using Microsoft.AspNetCore.Mvc;

namespace BodyStack.Server.Api;

public static class WeightEndpoints
{
    /// <summary>More than thirty years of daily weights.</summary>
    public const int MaxFileBytes = 256 * 1024;

    private const int MaxWeightBytes = 1024;

    /// <summary>Enough to find the mistake. The count says how many there are.</summary>
    private const int MaxSkippedLinesNamed = 20;

    public sealed record SetWeightRequest(decimal? Kg);

    public sealed record WeightResponse(DateOnly Date, decimal Kg);

    public sealed record WeightImportResponse(int Imported, int Skipped, IReadOnlyList<int> SkippedLines);

    public static void MapWeightEndpoints(this IEndpointRouteBuilder api)
    {
        var weights = api.MapGroup("/weights");

        weights.MapGet("/", async (
            RouteDate? from, RouteDate? to, CurrentAccount current, WeightStore store, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var range = DateRange.Create(from, to, clock, account, defaultDays: 365);
            var stored = await store.GetAsync(account.Id, range.From, range.To, cancellationToken);
            return stored.Select(weight => new WeightResponse(weight.Date, weight.Kilograms));
        });

        weights.MapPut("/{date}", async (
            RouteDate date, SetWeightRequest request, CurrentAccount current, WeightStore store, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            if (request.Kg is not { } kilograms || !WeightRecord.IsSensible(kilograms) || date.Value > Today(clock, account))
            {
                throw new BadHttpRequestException(
                    $"A weight is from {WeightRecord.MinKilograms} to {WeightRecord.MaxKilograms} kg, on a day that has come.");
            }

            await store.SetAsync(
                account.Id, new Dictionary<DateOnly, decimal> { [date.Value] = WeightRecord.Round(kilograms) }, cancellationToken);
            return Results.NoContent();
        }).WithMetadata(new RequestSizeLimitAttribute(MaxWeightBytes));

        weights.MapDelete("/{date}", async (
            RouteDate date, CurrentAccount current, WeightStore store, CancellationToken cancellationToken) =>
        {
            await store.DeleteAsync((await current.GetAsync()).Id, date.Value, cancellationToken);
            return Results.NoContent();
        });

        // The body is read here and not by the framework, so that the demo is refused before anything is read.
        weights.MapPost("/import", async (
            HttpRequest request, CurrentAccount current, WeightStore store, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var file = WeightsCsv.Parse(await ReadAsync(request, cancellationToken), Today(clock, account));
            if (file.Weights.Count == 0)
            {
                throw new WeightsUnreadableException();
            }

            await store.SetAsync(account.Id, file.Weights, cancellationToken);
            return new WeightImportResponse(
                file.Weights.Count, file.SkippedLines.Count, file.SkippedLines.Take(MaxSkippedLinesNamed).ToList());
        }).Accepts<string>("text/csv").WithMetadata(new RequestSizeLimitAttribute(MaxFileBytes));
    }

    private static DateOnly Today(TimeProvider clock, Account account)
        => DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());

    private static async Task<string> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        var content = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (content.Length + read > MaxFileBytes)
            {
                throw new BadHttpRequestException("The file is too large.", StatusCodes.Status413PayloadTooLarge);
            }

            content.Write(buffer, 0, read);
        }

        return Encoding.UTF8.GetString(content.GetBuffer(), 0, (int)content.Length);
    }
}
