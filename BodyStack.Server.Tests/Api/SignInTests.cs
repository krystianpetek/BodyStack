using System.Net;
using BodyStack.Server.Application.Accounts;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class SignInTests(ApiFixture fixture)
{
    private static readonly string[] OpenEndpoints =
    [
        "GET /api/health", "GET /api/account/", "POST /api/account/sign-in", "POST /api/account/sign-out",
        "POST /api/demo",
    ];

    private readonly BodyStackApi _api = fixture.Api;

    [Fact]
    public void Only_health_sign_in_and_the_demo_are_open()
    {
        var open = ApiEndpoint.AllOf(_api).Where(e => e.IsOpen).Select(e => $"{e.Method} {e.Pattern}");

        Assert.Equal(OpenEndpoints.Order(), open.Order());
    }

    [Fact]
    public async Task Every_other_endpoint_answers_401_without_sign_in()
    {
        var client = _api.CreateTestClient();
        await client.Http.GetAsync("/api/account");

        var closed = ApiEndpoint.AllOf(_api).Where(e => !e.IsOpen).ToList();
        Assert.NotEmpty(closed);
        foreach (var endpoint in closed)
        {
            var response = await client.SendAsync(new HttpMethod(endpoint.Method), endpoint.Url, new { });
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{endpoint} answered {response.StatusCode}");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Http.PostAsync("/hubs/months/negotiate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Http.GetAsync("/api/does-not-exist")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/api/health")).StatusCode);
    }

    [Fact]
    public async Task Every_state_changing_endpoint_needs_a_csrf_token()
    {
        var client = await _api.SignInConnectedAccountAsync();

        var changing = ApiEndpoint.AllOf(_api).Where(e => e.Method != "GET").ToList();
        Assert.Equal(8, changing.Count);
        foreach (var endpoint in changing)
        {
            // Sent with the cookies but without the header, as another site would make the browser do.
            var request = new HttpRequestMessage(new HttpMethod(endpoint.Method), endpoint.Url);
            if (endpoint.Method == "PUT" || endpoint.Url.EndsWith("sign-in"))
            {
                request.Content = new StringContent("{}", null, "application/json");
            }

            var response = await client.Http.SendAsync(request);

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{endpoint} answered {response.StatusCode}");
            Assert.Contains("invalid_csrf_token", await response.Content.ReadAsStringAsync());
        }

        Assert.Equal(("connected", "connected"), await client.GetConnectionsAsync());
    }

    [Fact]
    public async Task Signing_in_and_out_works()
    {
        var client = await _api.SignInNewAccountAsync("anna");

        var account = await client.GetJsonAsync("/api/account");
        Assert.Equal("anna@example.com", account.GetProperty("email").GetString());
        Assert.False(account.GetProperty("isDemo").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(HttpMethod.Post, "/api/account/sign-out")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Http.GetAsync("/api/account")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.SignInAsync("anna@example.com", BodyStackApi.Password)).StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_an_unknown_email_and_a_locked_account_look_the_same()
    {
        await _api.CreateAccountAsync("locked");
        var client = _api.CreateTestClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SignInAsync("nobody@example.com", "whatever it is")).StatusCode);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SignInAsync("locked@example.com", "wrong")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SignInAsync("locked@example.com", BodyStackApi.Password)).StatusCode);
    }

    [Fact]
    public async Task Sign_in_is_rate_limited()
    {
        var client = _api.CreateTestClient();

        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
        {
            answers.Add((await client.SignInAsync("nobody@example.com", "wrong")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, answers[^1]);
        Assert.All(answers[..^1], answer => Assert.Equal(HttpStatusCode.Unauthorized, answer));
    }

    [Fact]
    public async Task The_create_account_command_does_not_take_a_password()
        => Assert.Equal(1, await CreateAccountCommand.RunAsync(_api.Services, ["--email", "x@example.com", "--password", "secret"]));
}
