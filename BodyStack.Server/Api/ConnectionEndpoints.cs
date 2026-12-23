using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;

namespace BodyStack.Server.Api;

public static class ConnectionEndpoints
{
    public sealed record ConnectFitatuRequest(string? Username, string? Password);

    public sealed record ConnectSuuntoRequest(string? Token);

    public sealed record ConnectIntervalsRequest(string? ApiKey);

    /// <param name="Arrived">What has come from intervals.icu so far. Null for the other services.</param>
    /// <param name="IsChecking">Whether more of it may be on its way.</param>
    public sealed record ConnectionResponse(
        ConnectionService Service, ConnectionStatus Status, IReadOnlyList<IntervalsArrival>? Arrived = null, bool IsChecking = false);

    public static void MapConnectionEndpoints(this IEndpointRouteBuilder api)
    {
        var connections = api.MapGroup("/connections");

        connections.MapGet("/", async (
            CurrentAccount current, ConnectionStore store, IntervalsData intervals, IntervalsHistory history, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();

            // Asked first, so that a fetch ending in between is not missed.
            var state = await intervals.StartRefreshWhenDueAsync(account, cancellationToken);
            var response = new List<ConnectionResponse>();
            foreach (var service in Enum.GetValues<ConnectionService>())
            {
                var status = await store.GetStatusAsync(account.Id, service, cancellationToken);
                response.Add(service == ConnectionService.Intervals && status != ConnectionStatus.Disconnected
                    ? new(service, status, await history.GetArrivedAsync(account.Id, cancellationToken), state == UpdateState.Checking)
                    : new(service, status));
            }

            return response;
        });

        // After a service did not answer, it is left alone for a while. This lets the next page ask it right away.
        connections.MapPost("/retry", async (CurrentAccount current, BackgroundFetches fetches) =>
        {
            fetches.ForgetFailures((await current.GetAsync()).Id);
            return Results.NoContent();
        });

        connections.MapPut("/fitatu", async (
            ConnectFitatuRequest request, CurrentAccount current, FitatuMeals fitatu, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                throw new BadHttpRequestException("Username and password are required.");
            }

            await fitatu.ConnectAsync(await current.GetAsync(), request.Username, request.Password, cancellationToken);
            return Results.NoContent();
        });

        connections.MapDelete("/fitatu", async (CurrentAccount current, FitatuMeals fitatu, CancellationToken cancellationToken) =>
        {
            await fitatu.DisconnectAsync((await current.GetAsync()).Id, cancellationToken);
            return Results.NoContent();
        });

        connections.MapPut("/suunto", async (
            ConnectSuuntoRequest request, CurrentAccount current, SuuntoWatch suunto, CancellationToken cancellationToken) =>
        {
            await suunto.ConnectAsync(await current.GetAsync(), RequireToken(request.Token), cancellationToken);
            return Results.NoContent();
        });

        connections.MapDelete("/suunto", async (CurrentAccount current, SuuntoWatch suunto, CancellationToken cancellationToken) =>
        {
            await suunto.DisconnectAsync((await current.GetAsync()).Id, cancellationToken);
            return Results.NoContent();
        });

        connections.MapPut("/intervals", async (
            ConnectIntervalsRequest request, CurrentAccount current, IntervalsData intervals, CancellationToken cancellationToken) =>
        {
            await intervals.ConnectAsync(await current.GetAsync(), RequireToken(request.ApiKey), cancellationToken);
            return Results.NoContent();
        });

        connections.MapPost("/intervals/refresh", async (
            CurrentAccount current, IntervalsData intervals, CancellationToken cancellationToken) =>
        {
            await intervals.RefreshAsync(await current.GetAsync(), cancellationToken);
            return Results.NoContent();
        });

        connections.MapDelete("/intervals", async (
            CurrentAccount current, IntervalsData intervals, CancellationToken cancellationToken) =>
        {
            await intervals.DisconnectAsync((await current.GetAsync()).Id, cancellationToken);
            return Results.NoContent();
        });
    }

    /// <summary>Tokens travel in a header, so they may only hold printable ASCII.</summary>
    private static string RequireToken(string? text)
    {
        var token = text?.Trim();
        return string.IsNullOrEmpty(token) || token.Any(c => c is < '!' or > '~')
            ? throw new BadHttpRequestException("A valid token is required.")
            : token;
    }
}
