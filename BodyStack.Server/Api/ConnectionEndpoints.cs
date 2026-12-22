using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;

namespace BodyStack.Server.Api;

public static class ConnectionEndpoints
{
    public sealed record ConnectFitatuRequest(string? Username, string? Password);

    public sealed record ConnectSuuntoRequest(string? Token);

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
            // The token travels in a header, so it may only hold printable ASCII.
            var token = request.Token?.Trim();
            if (string.IsNullOrEmpty(token) || token.Any(c => c is < '!' or > '~'))
            {
                throw new BadHttpRequestException("A valid token is required.");
            }

            await suunto.ConnectAsync(await current.GetAsync(), token, cancellationToken);
            return Results.NoContent();
        });

        connections.MapDelete("/suunto", async (CurrentAccount current, SuuntoWatch suunto, CancellationToken cancellationToken) =>
        {
            await suunto.DisconnectAsync((await current.GetAsync()).Id, cancellationToken);
            return Results.NoContent();
        });
    }
}
