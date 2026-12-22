using System.Diagnostics;
using System.Net;
using System.Text.Json;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class DemoTests(ApiFixture fixture) : IDisposable
{
    private readonly BodyStackApi _api = fixture.Api;
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task A_visitor_opens_the_demo_leaves_it_and_can_go_on_to_the_real_sign_in()
    {
        await _api.CreateAccountAsync("owner-after-demo");
        var visitor = await _api.OpenDemoAsync();

        var account = await visitor.GetJsonAsync("/api/account");
        Assert.True(account.GetProperty("isDemo").GetBoolean());
        Assert.Equal(("connected", "connected"), await visitor.GetConnectionsAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await visitor.SignInAsync("owner-after-demo@example.com", BodyStackApi.Password)).StatusCode);
        Assert.False((await visitor.GetJsonAsync("/api/account")).GetProperty("isDemo").GetBoolean());

        var other = await _api.OpenDemoAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await other.SendAsync(HttpMethod.Post, "/api/account/sign-out")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.Http.GetAsync("/api/account")).StatusCode);
    }

    [Fact]
    public async Task The_demo_account_has_no_password_and_cannot_be_signed_in_to()
    {
        using var scope = _api.Services.CreateScope();
        var account = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(a => a.IsDemo);
        Assert.Null(account.PasswordHash);

        var client = _api.CreateTestClient();
        foreach (var password in new[] { "", "demo", BodyStackApi.Password })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SignInAsync(DemoAccount.Email, password)).StatusCode);
        }
    }

    [Fact]
    public async Task Everything_that_changes_something_is_refused()
    {
        var visitor = await _api.OpenDemoAsync();
        string[] allowed = ["/api/demo", "/api/account/sign-in", "/api/account/sign-out", "/api/months/{month}/recalculate"];

        // Read from the routing table, so that a new endpoint is refused until someone decides otherwise.
        var refused = ApiEndpoint.AllOf(_api).Where(e => e.Method != "GET" && !allowed.Contains(e.Pattern)).ToList();
        Assert.NotEmpty(refused);
        foreach (var endpoint in refused)
        {
            var response = await visitor.SendAsync(new HttpMethod(endpoint.Method), endpoint.Url, new { username = "x", password = "secret", token = "x" });

            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{endpoint} answered {response.StatusCode}");
            Assert.Equal("demo_read_only", await ReadCodeAsync(response));
        }

        Assert.Equal(("connected", "connected"), await visitor.GetConnectionsAsync());
    }

    [Fact]
    public async Task The_demo_never_reaches_the_real_services()
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName) { UseOwnClients = true };
        var visitor = await api.OpenDemoAsync();

        foreach (var endpoint in ApiEndpoint.AllOf(api).Where(e => !e.Pattern.EndsWith("sign-out") && !e.Pattern.EndsWith("recalculate")))
        {
            await visitor.SendAsync(new HttpMethod(endpoint.Method), endpoint.Url, endpoint.Method == "GET" ? null : new { username = "x", password = "x", token = "x" });
        }

        await visitor.RecalculateAsync(DateTime.UtcNow.AddMonths(-1).ToString("yyyy-MM"));
        Assert.Empty(api.Network.Calls);

        // An ordinary account does reach them, so the check above would have noticed.
        var ordinary = await api.SignInNewAccountAsync();
        await ordinary.SendAsync(HttpMethod.Put, "/api/connections/fitatu", new { username = "x", password = "x" });
        await ordinary.SendAsync(HttpMethod.Put, "/api/connections/suunto", new { token = "x" });
        await ordinary.SendAsync(HttpMethod.Put, "/api/connections/intervals", new { apiKey = "x" });
        Assert.Equal(3, api.Network.Calls.Count);
    }

    [Fact]
    public async Task A_visitor_sees_and_changes_nothing_of_the_owner()
    {
        var month = DateTime.UtcNow.AddMonths(-1).ToString("yyyy-MM");
        var owner = await _api.SignInConnectedAccountAsync();
        await owner.RecalculateAsync(month);
        var before = await owner.Http.GetStringAsync($"/api/months/{month}");
        var visitor = await _api.OpenDemoAsync();

        foreach (var endpoint in ApiEndpoint.AllOf(_api).Where(e => e.Method == "GET"))
        {
            // Both around the owner's data and in the demo's own months.
            foreach (var url in new[] { endpoint.Url, endpoint.Pattern.Replace("{date}", $"{month}-20").Replace("{month}", month) })
            {
                Assert.DoesNotContain(owner.Name, await visitor.Http.GetStringAsync(url.Contains("export.csv") ? $"/api/months/{month}/export.csv" : url));
            }
        }

        await visitor.SendAsync(HttpMethod.Delete, "/api/connections/fitatu");
        await visitor.SendAsync(HttpMethod.Delete, "/api/connections/suunto");
        await visitor.RecalculateAsync(month);

        Assert.Equal(("connected", "connected"), await owner.GetConnectionsAsync());
        Assert.Equal(before, await owner.Http.GetStringAsync($"/api/months/{month}"));
    }

    [Fact]
    public async Task Progress_reaches_only_the_visitor_who_started_it_and_others_keep_a_whole_month()
    {
        var clock = new TestClock("2026-12-22 14:00:00 +01:00");
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, clock);
        var anna = await api.OpenDemoAsync();
        var ben = await api.OpenDemoAsync();
        var watcher = await api.OpenDemoAsync();
        var before = await watcher.Http.GetStringAsync("/api/months/2026-11");

        // Late enough for Identity to rebuild the cookies, which must not mix the visitors up.
        clock.SetTo("2026-12-22 15:00:00 +01:00");
        await anna.GetJsonAsync("/api/account");

        await using var annaUpdates = await anna.ListenAsync();
        await using var benUpdates = await ben.ListenAsync();
        await using var watcherUpdates = await watcher.ListenAsync();

        var time = Stopwatch.StartNew();
        foreach (var (visitor, month) in new[] { (anna, "2026-11"), (ben, "2026-10") })
        {
            Assert.Equal(HttpStatusCode.Accepted, (await visitor.SendAsync(HttpMethod.Post, $"/api/months/{month}/recalculate")).StatusCode);
        }

        var finished = Task.WhenAll(annaUpdates.WaitUntilFinishedAsync("2026-11"), benUpdates.WaitUntilFinishedAsync("2026-10"));
        while (!finished.IsCompleted)
        {
            Assert.Equal(before, await watcher.Http.GetStringAsync("/api/months/2026-11"));
            Assert.Equal(HttpStatusCode.OK, (await watcher.Http.GetAsync("/api/months/2026-11/export.csv")).StatusCode);
            await Task.Delay(100);
        }

        Assert.All(await finished, last => Assert.Null(last.Error));
        Assert.InRange(time.Elapsed.TotalSeconds, 2, 15);
        Assert.All(annaUpdates.Progress, p => Assert.Equal("2026-11", p.Month));
        Assert.All(benUpdates.Progress, p => Assert.Equal("2026-10", p.Month));
        Assert.Equal(30, annaUpdates.DaysReady.Count);
        Assert.Equal(31, benUpdates.DaysReady.Count);
        Assert.Empty(watcherUpdates.Progress);
        Assert.Equal(before, await watcher.Http.GetStringAsync("/api/months/2026-11"));
    }

    [Fact]
    public async Task Two_visitors_can_recalculate_the_same_month_at_once()
    {
        var month = DateTime.UtcNow.AddMonths(-2).ToString("yyyy-MM");
        var visitors = await Task.WhenAll(_api.OpenDemoAsync(), _api.OpenDemoAsync());
        var before = await visitors[0].Http.GetStringAsync($"/api/months/{month}");

        await Task.WhenAll(visitors.Select(visitor => visitor.RecalculateAsync(month)));

        Assert.Equal(before, await visitors[1].Http.GetStringAsync($"/api/months/{month}"));
    }

    [Fact]
    public async Task A_second_recalculation_at_once_is_refused_with_a_code_and_a_time_to_retry()
    {
        var visitor = await _api.OpenDemoAsync();
        var month = DateTime.UtcNow.AddMonths(-1).ToString("yyyy-MM");
        await using var updates = await visitor.ListenAsync();

        await visitor.SendAsync(HttpMethod.Post, $"/api/months/{month}/recalculate");
        var second = await visitor.SendAsync(HttpMethod.Post, $"/api/months/{month}/recalculate");

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal("recalculation_running", await ReadCodeAsync(second));
        Assert.True(second.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        await updates.WaitUntilFinishedAsync(month);
    }

    [Fact]
    public async Task Food_names_follow_the_language_of_the_request_and_numbers_do_not()
    {
        var visitor = await _api.OpenDemoAsync();
        var url = $"/api/days/{DateTime.UtcNow.AddDays(-1):yyyy-MM-dd}";

        var polish = await ReadInAsync("pl");
        var english = await ReadInAsync("en-GB");

        Assert.Contains("Śniadanie", polish);
        Assert.DoesNotContain("Breakfast", polish);
        Assert.Contains("Breakfast", english);
        Assert.DoesNotContain("Śniadanie", english);
        Assert.Contains("Breakfast", await ReadInAsync("de"));
        Assert.Equal(Numbers(polish), Numbers(english));

        async Task<string> ReadInAsync(string language)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url) { Headers = { { "Accept-Language", language } } };
            var day = JsonDocument.Parse(await (await visitor.Http.SendAsync(request)).Content.ReadAsStringAsync()).RootElement;
            return string.Join('\n', day.GetProperty("eaten").GetProperty("meals").EnumerateArray()
                .Select(meal => $"{meal.GetProperty("name").GetString()}: {meal.GetProperty("kcal")}"));
        }

        static IEnumerable<string> Numbers(string meals) => meals.Split('\n').Select(line => line.Split(':')[1]);
    }

    [Theory]
    [InlineData("2026-12-22 14:00:00 +01:00")]
    [InlineData("2027-01-01 00:00:05 +01:00")] // a new year has just begun
    [InlineData("2027-03-01 00:00:05 +01:00")] // the shortest story
    [InlineData("2027-03-28 03:00:05 +02:00")] // the clocks have just gone forward
    [InlineData("2027-10-31 02:30:00 +01:00")] // the hour that happens twice, second time
    public async Task The_demo_is_complete_the_moment_it_is_opened(string now)
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, new TestClock(now));

        await AssertCompleteAsync(await api.OpenDemoAsync(), DateOnly.Parse(now[..10]));
    }

    [Fact]
    public async Task The_demo_stays_complete_while_the_app_runs_into_a_new_day_month_and_year()
    {
        var clock = new TestClock("2026-12-31 23:59:30 +01:00");
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, clock);
        var visitor = await api.OpenDemoAsync();
        await AssertCompleteAsync(visitor, new DateOnly(2026, 12, 31));

        // Without a restart, and with everything just read still in memory.
        clock.SetTo("2027-01-01 00:00:05 +01:00");
        await AssertCompleteAsync(visitor, new DateOnly(2027, 1, 1));
        var lastDay = await visitor.Http.GetStringAsync("/api/days/2026-12-31");

        // Nobody came by for almost two weeks. The days in between are there all the same.
        clock.SetTo("2027-01-13 09:00:00 +01:00");
        await AssertCompleteAsync(visitor, new DateOnly(2027, 1, 13));
        Assert.Equal(lastDay, await visitor.Http.GetStringAsync("/api/days/2026-12-31"));
        var incomplete = (await visitor.GetJsonAsync("/api/months/2027-01")).GetProperty("days").EnumerateArray()
            .Where(d => d.GetProperty("state").GetString() == "incomplete");
        Assert.Equal(2, incomplete.Count());
    }

    [Fact]
    public async Task A_restart_changes_nothing_even_when_the_keys_are_lost()
    {
        var database = fixture.NewDatabase();
        string[] urls = ["/api/months/2026-11", "/api/days/2026-12-21", "/api/days/2026-12-19", "/api/tracking/export?format=csv"];

        var first = await ReadAllAsync(_keys);
        var otherKeys = Directory.CreateTempSubdirectory("bodystack-test-keys");
        var second = await ReadAllAsync(otherKeys);
        otherKeys.Delete(recursive: true);

        Assert.Equal(first, second);

        async Task<List<string>> ReadAllAsync(DirectoryInfo keys)
        {
            // Both within the same ten minutes, so today is the same as well.
            await using var api = new BodyStackApi(database, keys.FullName, new TestClock("2026-12-22 14:01:00 +01:00"));
            var visitor = await api.OpenDemoAsync();
            var answers = new List<string>();
            foreach (var url in urls)
            {
                answers.Add(await visitor.Http.GetStringAsync(url.Contains("tracking") ? $"{url}&to=2026-12-21" : url));
            }

            using var scope = api.Services.CreateScope();
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.CountAsync(a => a.IsDemo));
            return answers;
        }
    }

    [Fact]
    public async Task Days_outside_the_story_are_empty_and_not_an_error()
    {
        var visitor = await _api.OpenDemoAsync();

        var day = await visitor.GetJsonAsync("/api/days/2020-05-12");
        Assert.Equal("incomplete", day.GetProperty("state").GetString());
        Assert.Equal(2, day.GetProperty("missing").GetArrayLength());

        var month = await visitor.GetJsonAsync("/api/months/2020-06");
        Assert.All(month.GetProperty("days").EnumerateArray(), d =>
        {
            Assert.False(d.GetProperty("pending").GetBoolean());
            Assert.Equal(JsonValueKind.Null, d.GetProperty("eaten").ValueKind);
        });

        Assert.Equal("future", (await visitor.GetJsonAsync("/api/days/2090-01-01")).GetProperty("state").GetString());
    }

    [Fact]
    public async Task Only_the_months_of_the_story_can_be_exported()
    {
        await using var api = new BodyStackApi(
            fixture.NewDatabase(), _keys.FullName, new TestClock("2026-12-22 14:00:00 +01:00"));
        var visitor = await api.OpenDemoAsync();

        foreach (var export in new[] { "export", "export-weekly" })
        {
            Assert.Equal(HttpStatusCode.OK, await ExportAsync("2025-12-31", "2026-12-31"));
            Assert.Equal(HttpStatusCode.BadRequest, await ExportAsync("2025-11-30", "2026-11-22"));
            Assert.Equal(HttpStatusCode.BadRequest, await ExportAsync("2026-12-01", "2027-01-01"));

            async Task<HttpStatusCode> ExportAsync(string from, string to)
                => (await visitor.Http.GetAsync($"/api/tracking/{export}?from={from}&to={to}")).StatusCode;
        }
    }

    [Fact]
    public async Task Leaving_the_demo_does_not_end_it_for_others()
    {
        var clock = new TestClock("2026-12-22 14:00:00 +01:00");
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, clock);
        var leaving = await api.OpenDemoAsync();
        var staying = await api.OpenDemoAsync();

        await leaving.SendAsync(HttpMethod.Post, "/api/account/sign-out");
        clock.SetTo("2026-12-22 15:00:00 +01:00");

        Assert.Equal(HttpStatusCode.OK, (await staying.Http.GetAsync("/api/account")).StatusCode);
    }

    /// <summary>Every month of the story can be opened and exported, and its numbers add up.</summary>
    private static async Task AssertCompleteAsync(TestClient visitor, DateOnly today)
    {
        for (var age = 0; age <= 12; age++)
        {
            var name = new DateOnly(today.Year, today.Month, 1).AddMonths(-age).ToString("yyyy-MM");
            var month = await visitor.GetJsonAsync($"/api/months/{name}");
            var running = 0;
            var states = new List<string?>();

            foreach (var day in month.GetProperty("days").EnumerateArray())
            {
                states.Add(day.GetProperty("state").GetString());
                Assert.False(day.GetProperty("pending").GetBoolean());
                if (states[^1] == "complete")
                {
                    var balance = day.GetProperty("balance").GetInt32();
                    Assert.Equal(day.GetProperty("eaten").GetInt32() - day.GetProperty("burned").GetInt32(), balance);
                    running += balance;
                }

                Assert.Equal(running, day.GetProperty("runningBalance").GetInt32());
            }

            if (age > 0)
            {
                Assert.Equal(2, states.Count(state => state == "incomplete"));
                Assert.Equal(states.Count - 2, states.Count(state => state == "complete"));
            }

            Assert.Equal(HttpStatusCode.OK, (await visitor.Http.GetAsync($"/api/months/{name}/export.csv")).StatusCode);
        }

        var current = await visitor.GetJsonAsync($"/api/days/{today:yyyy-MM-dd}");
        Assert.Equal("current", current.GetProperty("state").GetString());
        Assert.NotEqual(JsonValueKind.Null, current.GetProperty("burned").ValueKind);
        Assert.Equal("complete", (await visitor.GetJsonAsync($"/api/days/{today.AddDays(-1):yyyy-MM-dd}")).GetProperty("state").GetString());
    }

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
        => JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
}
