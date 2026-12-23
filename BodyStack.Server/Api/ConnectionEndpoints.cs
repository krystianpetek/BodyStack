using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;

namespace BodyStack.Server.Api;

public static class ConnectionEndpoints
{
    public sealed record ConnectFitatuRequest(string? Username, string? Password);

    public sealed record ConnectSuuntoRequest(string? Token);

    public sealed record ConnectIntervalsRequest(string? ApiKey);

    public sealed record ConnectionResponse(ConnectionService Service, ConnectionStatus Status);

    public static void MapConnectionEndpoints(this IEndpointRouteBuilder api)
    {
        var connections = api.MapGroup("/connections");

        connections.MapGet("/", async (CurrentAccount current, ConnectionStore store, CancellationToken cancellationToken) =>
        {
            var account = await current.GetAsync();
            var response = new List<ConnectionResponse>();
            foreach (var service in Enum.GetValues<ConnectionService>())
            {
                response.Add(new(service, await store.GetStatusAsync(account.Id, service, cancellationToken)));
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
            ConnectIntervalsRequest request, CurrentAccount current, IntervalsWeights intervals, CancellationToken cancellationToken) =>
        {
            await intervals.ConnectAsync(await current.GetAsync(), RequireToken(request.ApiKey), cancellationToken);
            return Results.NoContent();
        });

        connections.MapPost("/intervals/refresh", async (
            CurrentAccount current, IntervalsWeights intervals, CancellationToken cancellationToken) =>
        {
            await intervals.RefreshAsync(await current.GetAsync(), cancellationToken);
            return Results.NoContent();
        });

        connections.MapDelete("/intervals", async (
            CurrentAccount current, IntervalsWeights intervals, CancellationToken cancellationToken) =>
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
