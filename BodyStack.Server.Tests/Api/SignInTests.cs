using System.Net;
using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Demo;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class SignInTests(ApiFixture fixture) : IDisposable
{
    private static readonly string[] OpenEndpoints =
    [
        "GET /api/health", "GET /api/account/", "POST /api/account/sign-in", "POST /api/account/sign-out",
        "POST /api/demo",
    ];

    private readonly BodyStackApi _api = fixture.Api;
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");

    public void Dispose() => _keys.Delete(recursive: true);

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
        Assert.Equal(21, changing.Count);
        foreach (var endpoint in changing)
        {
            // Sent with the cookies but without the header, as another site would make the browser do.
            var request = new HttpRequestMessage(new HttpMethod(endpoint.Method), endpoint.Url);
            if (endpoint.Method == "PUT" || endpoint.Url.EndsWith("sign-in") || endpoint.Url.EndsWith("races"))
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
    public async Task Signing_out_ends_the_sessions_in_other_browsers()
    {
        var clock = new TestClock("2026-12-22 14:00:00 +01:00");
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, clock);
        var first = await api.SignInNewAccountAsync("anna");
        var second = api.CreateTestClient();
        await second.SignInAsync("anna@example.com", BodyStackApi.Password);
        var somebodyElse = await api.SignInNewAccountAsync("ben");

        await first.SendAsync(HttpMethod.Post, "/api/account/sign-out");
        clock.SetTo("2026-12-22 14:05:00 +01:00");

        Assert.Equal(HttpStatusCode.Unauthorized, (await second.Http.GetAsync("/api/account")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await somebodyElse.Http.GetAsync("/api/account")).StatusCode);
    }

    [Fact]
    public async Task A_new_password_replaces_the_old_one_and_ends_every_session()
    {
        const string newPassword = "another long password";
        var clock = new TestClock("2026-12-22 14:00:00 +01:00");
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, clock);
        var client = await api.SignInNewAccountAsync("anna");

        Assert.Equal(0, await SetPasswordCommand.RunAsync(api.Services, ["--email", "anna@example.com"], () => newPassword));
        clock.SetTo("2026-12-22 14:05:00 +01:00");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Http.GetAsync("/api/account")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SignInAsync("anna@example.com", BodyStackApi.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.SignInAsync("anna@example.com", newPassword)).StatusCode);
    }

    [Theory]
    [InlineData("nobody@example.com", "a long new password")]
    [InlineData(DemoAccount.Email, "a long new password")]
    [InlineData("set-password@example.com", "short")]
    [InlineData("set-password@example.com", null)] // repeated differently
    public async Task A_password_is_not_set_for_the_wrong_account_or_when_it_is_no_good(string email, string? password)
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName);
        await api.CreateAccountAsync("set-password");

        Assert.Equal(1, await SetPasswordCommand.RunAsync(api.Services, ["--email", email], () => password));

        var client = api.CreateTestClient();
        Assert.Equal(HttpStatusCode.NoContent, (await client.SignInAsync("set-password@example.com", BodyStackApi.Password)).StatusCode);
    }

    [Fact]
    public async Task Passwords_are_never_taken_as_an_argument()
    {
        string[] arguments = ["--email", "x@example.com", "--password", "a long new password"];

        Assert.Equal(1, await CreateAccountCommand.RunAsync(_api.Services, arguments, NotAsked));
        Assert.Equal(1, await SetPasswordCommand.RunAsync(_api.Services, arguments, NotAsked));

        static string NotAsked() => throw new InvalidOperationException("The command should have stopped before this.");
    }
}
