using System.Net;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text.Json;
using BodyStack.Server.Api;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Application.Limits;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>What the app does for every request, whoever sends it and wherever it goes.</summary>
[Collection(ApiCollection.Name)]
public sealed class ProtectionTests(ApiFixture fixture) : IDisposable
{
    private const string OwnOrigin = "https://localhost";

    private readonly BodyStackApi _api = fixture.Api;
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task No_answer_of_the_api_is_cached()
    {
        var month = DateTime.UtcNow.AddMonths(-1).ToString("yyyy-MM");
        var visitor = await _api.OpenDemoAsync();
        var stranger = _api.CreateTestClient();

        foreach (var endpoint in ApiEndpoint.AllOf(_api).Where(e => e.Method == "GET"))
        {
            var url = endpoint.Pattern.Replace("{date}", $"{month}-20").Replace("{month}", month);
            var answer = await visitor.Http.GetAsync(url);
            Assert.True(answer.IsSuccessStatusCode, $"{url} answered {answer.StatusCode}");
            AssertNotCached(answer);
            AssertNotCached(await stranger.Http.GetAsync(url));
        }

        AssertNotCached(await visitor.Http.GetAsync("/api/tracking/export?format=csv"));
        AssertNotCached(await visitor.Http.GetAsync("/api/months/2020-01/export.csv"), HttpStatusCode.Conflict);
        AssertNotCached(await visitor.Http.GetAsync("/api/tracking/export?from=2020-01-01"), HttpStatusCode.BadRequest);
        AssertNotCached(await visitor.SendAsync(HttpMethod.Delete, "/api/connections/suunto"), HttpStatusCode.Forbidden);
        AssertNotCached(await visitor.Http.GetAsync("/api/does-not-exist.csv"), HttpStatusCode.NotFound);

        static void AssertNotCached(HttpResponseMessage answer, HttpStatusCode? status = null)
        {
            Assert.Equal(status ?? answer.StatusCode, answer.StatusCode);
            Assert.Equal("no-store", answer.Headers.CacheControl?.ToString());
        }
    }

    [Fact]
    public async Task Every_answer_carries_the_security_headers()
    {
        var http = _api.CreateDefaultClient(new Uri("https://bodystack.example.com"));

        foreach (var url in new[] { "/api/health", "/api/account", "/api/does-not-exist", "/not-a-file.js" })
        {
            var headers = (await http.GetAsync(url)).Headers;

            Assert.Equal(
                "default-src 'self'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'; object-src 'none'",
                Assert.Single(headers.GetValues("Content-Security-Policy")));
            Assert.Equal("nosniff", Assert.Single(headers.GetValues("X-Content-Type-Options")));
            Assert.Equal("same-origin", Assert.Single(headers.GetValues("Referrer-Policy")));

            // Neither includeSubDomains nor preload: this app does not decide for other hosts.
            Assert.Equal("max-age=31536000", Assert.Single(headers.GetValues("Strict-Transport-Security")));
        }
    }

    [Fact]
    public async Task A_large_request_is_refused()
    {
        // The limit belongs to the real web server, which the other tests do without.
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName);
        api.UseKestrel(0);
        api.StartServer();
        using var http = api.CreateClient();
        http.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(60 * 1024));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await SendAsync(65 * 1024));

        async Task<HttpStatusCode> SendAsync(int size)
        {
            var body = new StringContent($$"""{"password":"{{new string('x', size)}}"}""", new MediaTypeHeaderValue("application/json"));
            return (await http.PostAsync("/api/account/sign-in", body)).StatusCode;
        }
    }

    [Fact]
    public async Task An_office_can_browse_quickly_but_one_address_cannot_ask_without_end()
    {
        const string office = "198.51.100.77";
        var date = DateTime.UtcNow.AddDays(-3).ToString("yyyy-MM-dd");
        var people = new List<TestClient>();
        for (var i = 0; i < 5; i++)
        {
            var person = _api.CreateTestClient(office);
            await person.Http.GetAsync("/api/account");
            await person.SendAsync(HttpMethod.Post, "/api/demo");
            people.Add(person);
        }

        // Each of them clicks through a hundred days as fast as the answers come.
        var browsing = await Task.WhenAll(people.Select(async person =>
        {
            var answers = new List<HttpStatusCode>();
            for (var i = 0; i < 100; i++)
            {
                answers.Add((await person.Http.GetAsync($"/api/days/{date}")).StatusCode);
            }

            return answers;
        }));
        Assert.All(browsing.SelectMany(answers => answers), answer => Assert.Equal(HttpStatusCode.OK, answer));

        var flood = await Task.WhenAll(Enumerable.Range(0, 3 * RequestLimits.Burst).Select(_ => people[0].Http.GetAsync("/api/health")));
        var refused = flood.First(answer => answer.StatusCode == HttpStatusCode.TooManyRequests);
        Assert.True(refused.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal("too_many_requests", await ReadCodeAsync(refused));

        Assert.Equal(HttpStatusCode.OK, (await _api.CreateTestClient().Http.GetAsync("/api/health")).StatusCode);
    }

    [Fact]
    public async Task Exports_wait_while_too_many_are_running()
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName);
        var account = await api.SignInConnectedAccountAsync();
        var limits = api.Services.GetRequiredService<ExportLimits>();
        var places = new List<IDisposable>();
        for (var i = 0; i < RunningLimits.MaxRunningPerAccount; i++)
        {
            places.Add(await limits.WaitAsync(account.AccountId.ToString(), $"address {i}", default));
        }

        var exports = ApiEndpoint.AllOf(api).Where(e => e.Pattern.Contains("export")).ToList();
        Assert.Equal(4, exports.Count);
        foreach (var export in exports)
        {
            var answer = account.Http.GetAsync(export.Url);
            await Assert.ThrowsAsync<TimeoutException>(() => answer.WaitAsync(TimeSpan.FromSeconds(1)));

            places[0].Dispose();
            await answer.WaitAsync(TimeSpan.FromSeconds(10));
            places[0] = await limits.WaitAsync(account.AccountId.ToString(), "address 0", default);
        }
    }

    /// <summary>Each reads up to a year, so without a limit a flood of them would use up the memory.</summary>
    [Fact]
    public async Task Checks_and_race_plans_wait_while_too_many_are_running()
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName);
        var limits = api.Services.GetRequiredService<AnswerLimits>();
        foreach (var client in new[] { await api.SignInConnectedAccountAsync(), await api.OpenDemoAsync() })
        {
            var id = client.AccountId != default ? client.AccountId : await FindDemoAsync(api);
            foreach (var url in new[] { "/api/checks/nights", "/api/checks/watch", "/api/races/plan" })
            {
                var places = new List<IDisposable>();
                for (var i = 0; i < RunningLimits.MaxRunningPerAccount; i++)
                {
                    places.Add(await limits.WaitAsync(id.ToString(), $"address {i}", default));
                }

                var answer = client.Http.GetAsync(url);
                await Assert.ThrowsAsync<TimeoutException>(() => answer.WaitAsync(TimeSpan.FromMilliseconds(700)));

                places.ForEach(place => place.Dispose());
                Assert.Equal(HttpStatusCode.OK, (await answer.WaitAsync(TimeSpan.FromSeconds(10))).StatusCode);
            }
        }

        static async Task<Guid> FindDemoAsync(BodyStackApi api)
        {
            using var scope = api.Services.CreateScope();
            return (await scope.ServiceProvider.GetRequiredService<DemoAccount>().GetAsync(default)).Id;
        }
    }

    [Fact]
    public async Task Months_wait_while_too_many_are_read_but_not_for_checks()
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName);
        var account = await api.SignInConnectedAccountAsync();
        var checks = await TakeAllPlacesAsync(api.Services.GetRequiredService<AnswerLimits>());
        Assert.Equal(HttpStatusCode.OK, (await account.Http.GetAsync("/api/months/2025-05")).StatusCode);

        var months = await TakeAllPlacesAsync(api.Services.GetRequiredService<MonthLimits>());
        var answer = account.Http.GetAsync("/api/months/2025-05");
        await Assert.ThrowsAsync<TimeoutException>(() => answer.WaitAsync(TimeSpan.FromMilliseconds(700)));

        months.ForEach(place => place.Dispose());
        Assert.Equal(HttpStatusCode.OK, (await answer.WaitAsync(TimeSpan.FromSeconds(10))).StatusCode);
        checks.ForEach(place => place.Dispose());

        async Task<List<IDisposable>> TakeAllPlacesAsync(RunningLimits limits)
        {
            var places = new List<IDisposable>();
            for (var i = 0; i < RunningLimits.MaxRunningPerAccount; i++)
            {
                places.Add(await limits.WaitAsync(account.AccountId.ToString(), $"address {i}", default));
            }

            return places;
        }
    }

    /// <summary>Ten people behind one address, each with ten months on the way at once.</summary>
    [Fact]
    public async Task An_office_can_switch_months_quickly()
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName);
        var people = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            var person = api.CreateTestClient("198.51.100.78");
            await person.Http.GetAsync("/api/account");
            await person.SendAsync(HttpMethod.Post, "/api/demo");
            return person;
        }));

        var answers = await Task.WhenAll(people.SelectMany(person => Enumerable.Range(0, 10)
            .Select(i => person.Http.GetAsync($"/api/months/{DateTime.UtcNow.AddMonths(-i):yyyy-MM}"))));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
    }

    [Fact]
    public async Task A_real_account_can_export_a_year()
    {
        var account = await _api.SignInConnectedAccountAsync();

        Assert.Equal(HttpStatusCode.OK, (await account.Http.GetAsync("/api/tracking/export?from=2024-01-01&to=2024-12-31")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await account.Http.GetAsync("/api/tracking/export?from=2024-01-01&to=2025-01-01")).StatusCode);
    }

    [Fact]
    public async Task Only_the_apps_own_pages_can_open_live_updates()
    {
        var visitor = await _api.OpenDemoAsync();

        using var own = await visitor.OpenWebSocketAsync(OwnOrigin);
        Assert.Equal(WebSocketState.Open, own.State);

        foreach (var origin in new[] { "https://other.localhost", "https://localhost:8443", "http://localhost", "https://localhost.example.com", "null" })
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => visitor.OpenWebSocketAsync(origin));

            var negotiate = new HttpRequestMessage(HttpMethod.Post, "/hubs/months/negotiate?negotiateVersion=1") { Headers = { { "Origin", origin } } };
            Assert.Equal(HttpStatusCode.Forbidden, (await visitor.Http.SendAsync(negotiate)).StatusCode);
        }
    }

    [Fact]
    public async Task One_address_can_hold_only_so_many_live_connections()
    {
        var visitor = await _api.OpenDemoAsync();
        var connections = new List<WebSocket>();
        for (var i = 0; i < RequestLimits.MaxLiveConnections; i++)
        {
            connections.Add(await visitor.OpenWebSocketAsync(OwnOrigin));
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => visitor.OpenWebSocketAsync(OwnOrigin));
        using var other = await (await _api.OpenDemoAsync()).OpenWebSocketAsync(OwnOrigin);

        foreach (var connection in connections)
        {
            connection.Dispose();
        }
    }

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
        => JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
}
