using System.Net;
using System.Text.Json;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Integrations;

internal static class ServiceCall
{
    /// <summary>Turns everything that can go wrong while talking to a service into one of our own exceptions.</summary>
    /// <param name="isForbiddenAboutToken">
    /// Whether 403 says that the token is wrong. It can also come from a guard that has seen too many requests.
    /// </param>
    public static async Task<T> RunAsync<T>(
        ConnectionService service, Func<Task<T>> call, CancellationToken cancellationToken, bool isForbiddenAboutToken = true)
    {
        try
        {
            return await call();
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized
            || (ex.StatusCode is HttpStatusCode.Forbidden && isForbiddenAboutToken))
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

    /// <summary>
    /// Gives up after a while. The client's own timeout ends with the first bytes of an answer, so a service that stops
    /// in the middle of it would never let go.
    /// </summary>
    public static async Task<T> WithinAsync<T>(
        ConnectionService service, TimeSpan limit, Func<CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(limit);
        try
        {
            return await call(limited.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException(service, ex);
        }
    }

    public static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }
}
