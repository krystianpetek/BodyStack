using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BodyStack.Server.Api;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>In production a proxy ends HTTPS and passes plain HTTP on, with the visitor's details in headers.</summary>
[Collection(ApiCollection.Name)]
public sealed class ReverseProxyTests(ApiFixture fixture)
{
    public const string TrustedNetwork = "172.30.0.0/16";

    private const string Proxy = "172.30.0.7";
    private const string Stranger = "203.0.113.9";

    private readonly BodyStackApi _api = fixture.Api;

    [Fact]
    public async Task Signing_in_works_behind_a_proxy_that_ends_https()
    {
        var name = $"user{Guid.NewGuid():N}";
        await _api.CreateAccountAsync(name);

        // Cookies are handled by hand, because here only the visitor's browser sees HTTPS.
        var http = _api.CreateDefaultClient(new Uri("http://localhost"));
        var cookies = new Dictionary<string, string>();

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/account")).StatusCode);
        var signIn = await SendAsync(
            HttpMethod.Post, "/api/account/sign-in", new { email = $"{name}@example.com", password = BodyStackApi.Password });
        Assert.Equal(HttpStatusCode.NoContent, signIn.StatusCode);

        var account = await SendAsync(HttpMethod.Get, "/api/account");
        Assert.Equal(HttpStatusCode.OK, account.StatusCode);
        Assert.Contains(name, (await account.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("email").GetString());

        async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null)
        {
            var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
            request.Headers.Add(TestClient.AddressHeader, Proxy);
            request.Headers.Add("X-Forwarded-Proto", "https");
            request.Headers.Add("X-Forwarded-For", "198.51.100.20");
            request.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", cookies.Select(c => $"{c.Key}={c.Value}")));
            request.Headers.TryAddWithoutValidation(Csrf.HeaderName, cookies.GetValueOrDefault(Csrf.CookieName));

            var response = await http.SendAsync(request);
            foreach (var cookie in response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [])
            {
                Assert.Contains("secure", cookie);
                var pair = cookie.Split(';')[0].Split('=', 2);
                cookies[pair[0]] = pair[1];
            }

            return response;
        }
    }

    [Fact]
    public async Task Visitors_behind_the_proxy_are_rate_limited_separately()
        => Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await TrySigningInFromManyAddressesAsync(Proxy));

    [Fact]
    public async Task A_stranger_cannot_dodge_the_rate_limit_by_making_up_addresses()
        => Assert.Contains(HttpStatusCode.TooManyRequests, await TrySigningInFromManyAddressesAsync(Stranger));

    private async Task<List<HttpStatusCode>> TrySigningInFromManyAddressesAsync(string sender)
    {
        var http = _api.CreateDefaultClient(new Uri("https://localhost"));
        var answers = new List<HttpStatusCode>();
        for (var i = 1; i <= 12; i++)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/account/sign-in") { Content = JsonContent.Create(new { }) };
            request.Headers.Add(TestClient.AddressHeader, sender);
            request.Headers.Add("X-Forwarded-For", $"198.51.100.{i}");
            answers.Add((await http.SendAsync(request)).StatusCode);
        }

        return answers;
    }
}
