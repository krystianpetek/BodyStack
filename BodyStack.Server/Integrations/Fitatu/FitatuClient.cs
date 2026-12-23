using System.Net.Http.Headers;
using System.Text.Json;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Infrastructure.Http;
using BodyStack.Server.Security;
using Microsoft.Extensions.Options;

namespace BodyStack.Server.Integrations.Fitatu;

public sealed class FitatuClient(HttpClient http, IOptions<FitatuOptions> options, JwtParser jwtParser) : IFitatuClient
{
    public Task<FitatuLogin> LoginAsync(string username, string password, CancellationToken cancellationToken)
        => SignInAsync(
            "/api/login", new() { ["_username"] = username, ["_password"] = password }, null, cancellationToken);

    public Task<FitatuLogin> RefreshTokenAsync(string userId, string refreshToken, CancellationToken cancellationToken)
        => SignInAsync(
            "/api/token/refresh", new() { ["_user_id"] = userId, ["refresh_token"] = refreshToken }, refreshToken, cancellationToken);

    public Task<IReadOnlyList<Meal>> GetMealsAsync(
        string userId, DateOnly date, string token, CancellationToken cancellationToken)
        => ServiceCall.RunAsync(
            ConnectionService.Fitatu,
            async () => await RetryPolicy.ForReads.ExecuteAsync(
                async ct =>
                {
                    var path = $"/api/diet-and-activity-plan/{Uri.EscapeDataString(userId)}/day/{date:yyyy-MM-dd}";
                    using var request = CreateRequest(HttpMethod.Get, path);
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                    using var json = await SendAsync(request, ct);
                    return FitatuDayParser.Parse(json.RootElement);
                },
                cancellationToken),
            cancellationToken,
            isForbiddenAboutToken: false);

    /// <param name="presentRefreshToken">Stays in use when the answer brings no other. Null when signing in.</param>
    private Task<FitatuLogin> SignInAsync(
        string path, Dictionary<string, string> form, string? presentRefreshToken, CancellationToken cancellationToken)
        => ServiceCall.RunAsync(
            ConnectionService.Fitatu,
            async () =>
            {
                using var request = CreateRequest(HttpMethod.Post, path);
                request.Content = new FormUrlEncodedContent(form);

                using var json = await SendAsync(request, cancellationToken);
                var token = json.RootElement.GetProperty("token").GetString();
                var refreshToken = json.RootElement.TryGetProperty("refresh_token", out var issued) ? issued.GetString() : presentRefreshToken;
                if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(refreshToken))
                {
                    throw new JsonException("The Fitatu answer has no token or refresh token.");
                }

                return new FitatuLogin(jwtParser.ExtractUserId(token), token, refreshToken);
            },
            cancellationToken,
            isForbiddenAboutToken: presentRefreshToken is null);

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation("api-key", options.Value.ApiKey);
        request.Headers.TryAddWithoutValidation("api-secret", options.Value.ApiSecret ?? "");
        return request;
    }

    private async Task<JsonDocument> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await ServiceCall.ReadJsonAsync(response, cancellationToken);
    }
}
