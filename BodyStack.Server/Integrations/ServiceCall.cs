using System.Net;
using System.Text.Json;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Integrations;

internal static class ServiceCall
{
    /// <summary>Turns everything that can go wrong while talking to a service into one of our own exceptions.</summary>
    public static async Task<T> RunAsync<T>(ConnectionService service, Func<Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call();
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new ServiceUnauthorizedException(service);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not DomainException)
        {
            // Network failures, timeouts and answers in a shape we do not know.
            throw new ServiceUnavailableException(service, ex);
        }
    }

    public static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }
}
