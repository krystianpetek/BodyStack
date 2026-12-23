using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Checks;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Checks;

namespace BodyStack.Server.Api;

public static class CheckEndpoints
{
    private const int DefaultWeeks = 12;

    public static void MapCheckEndpoints(this IEndpointRouteBuilder api)
    {
        var checks = api.MapGroup("/checks");

        checks.MapGet("/nights", async (
            string? cause, string? effect, CurrentAccount current, CheckReader reader, CancellationToken cancellationToken) =>
        {
            var question = new NightQuestion(Parse(cause, CheckCause.Deficit), Parse(effect, CheckEffect.Hrv));
            return NightCheckView.Create(await reader.CompareNightsAsync(await current.GetAsync(), question, cancellationToken));
        }).LimitAnswers();

        checks.MapGet("/watch", async (
            int? weeks,
            CurrentAccount current,
            CheckReader reader,
            IntervalsWeights intervals,
            ConnectionStore connections,
            CancellationToken cancellationToken) =>
        {
            var period = weeks ?? DefaultWeeks;
            if (!WatchCheck.Periods.Contains(period))
            {
                throw new BadHttpRequestException($"A period is one of {string.Join(", ", WatchCheck.Periods)} weeks.");
            }

            var account = await current.GetAsync();
            await intervals.RefreshWhenDueAsync(account, cancellationToken);
            return WatchCheckView.Create(
                await reader.CheckWatchAsync(account, period, cancellationToken),
                new(
                    await connections.GetStatusAsync(account.Id, ConnectionService.Intervals, cancellationToken),
                    await connections.GetFetchedAtAsync(account.Id, ConnectionService.Intervals, cancellationToken)));
        }).LimitAnswers();
    }

    /// <summary>Takes the names as the answers spell them. The framework itself would insist on the capital letter.</summary>
    private static T Parse<T>(string? name, T whenMissing)
        where T : struct, Enum
        => name is null ? whenMissing
            : Enum.TryParse<T>(name, ignoreCase: true, out var value) && Enum.IsDefined(value) ? value
            : throw new BadHttpRequestException("There is no such question.");
}
