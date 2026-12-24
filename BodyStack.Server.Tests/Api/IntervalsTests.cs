using System.Net;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class IntervalsTests(ApiFixture fixture) : IDisposable
{
    private const string Weights = "/api/weights?from=2036-05-01&to=2036-06-30";
    private const string Watch = "/api/checks/watch";

    private readonly BodyStackApi _api = fixture.Api;
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");
    private readonly TestClock _clock = new("2036-06-20 12:00:00 +02:00");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task Connecting_brings_the_whole_history_and_disconnecting_takes_it_away_again()
    {
        await using var api = NewApi();
        var client = await api.SignInNewAccountAsync("ola");
        api.FakeServices.Weights["ola"] = new() { [new(2015, 1, 1)] = 70, [new(2036, 5, 2)] = 74.5m, [new(2036, 5, 3)] = 74.2m };
        await client.SendAsync(HttpMethod.Put, "/api/weights/2036-05-04", new { kg = 73 });

        await client.ConnectIntervalsAsync();

        Assert.Equal((new DateOnly(2000, 1, 1), new DateOnly(2036, 6, 20)), Asked(api).Single());
        Assert.Equal(
            """[{"date":"2036-05-02","kg":74.50,"source":"intervals"},{"date":"2036-05-03","kg":74.20,"source":"intervals"},{"date":"2036-05-04","kg":73.00,"source":"manual"}]""",
            await client.Http.GetStringAsync(Weights));
        Assert.Contains("70.00", await client.Http.GetStringAsync("/api/weights?from=2015-01-01&to=2015-01-02"));

        await client.SendAsync(HttpMethod.Delete, "/api/connections/intervals");

        Assert.Equal("""[{"date":"2036-05-04","kg":73.00,"source":"manual"}]""", await client.Http.GetStringAsync(Weights));
        Assert.Equal("[]", await client.Http.GetStringAsync("/api/weights?from=2015-01-01&to=2015-01-02"));
    }

    [Fact]
    public async Task A_weight_of_ones_own_wins_and_the_imported_one_is_back_when_it_is_deleted()
    {
        await using var api = NewApi();
        var client = await api.SignInNewAccountAsync("ola");
        api.FakeServices.Weights["ola"] = new() { [new(2036, 6, 1)] = 74.5m };
        await client.SendAsync(HttpMethod.Put, "/api/weights/2036-06-01", new { kg = 73 });
        await client.ConnectIntervalsAsync();
        Assert.Equal("""[{"date":"2036-06-01","kg":73.00,"source":"manual"}]""", await client.Http.GetStringAsync(Weights));

        _clock.SetTo("2036-06-20 12:05:00 +02:00");
        await client.SendAsync(HttpMethod.Post, "/api/connections/intervals/refresh");
        Assert.Contains("73.00", await client.Http.GetStringAsync(Weights));

        await client.SendAsync(HttpMethod.Delete, "/api/weights/2036-06-01");
        await client.SendAsync(HttpMethod.Delete, "/api/weights/2036-06-01");
        Assert.Equal("""[{"date":"2036-06-01","kg":74.50,"source":"intervals"}]""", await client.Http.GetStringAsync(Weights));
    }

    [Fact]
    public async Task Recent_days_are_refreshed_once_an_hour_and_follow_what_was_corrected_or_deleted_there()
    {
        await using var api = NewApi();
        var client = await api.SignInNewAccountAsync("ola");
        api.FakeServices.Weights["ola"] = new() { [new(2036, 5, 2)] = 75, [new(2036, 6, 1)] = 74, [new(2036, 6, 2)] = 74 };
        await client.ConnectIntervalsAsync();
        api.FakeServices.Weights["ola"] = new() { [new(2036, 6, 1)] = 73, [new(2036, 6, 20)] = 72 };

        _clock.SetTo("2036-06-20 12:50:00 +02:00");
        await client.Http.GetAsync(Weights);
        await api.WaitForFetchesAsync();
        Assert.Single(Asked(api));

        _clock.SetTo("2036-06-20 13:01:00 +02:00");
        await Task.WhenAll(client.Http.GetAsync(Weights), client.Http.GetAsync(Watch), client.Http.GetAsync(Weights));
        await api.WaitForFetchesAsync();

        // Two requests with one reason to ask are enough. Weights from before the window stay as they were.
        Assert.Equal((new DateOnly(2036, 5, 21), new DateOnly(2036, 6, 20)), Asked(api).Skip(1).Single());
        Assert.Equal(["2036-05-02", "2036-06-01", "2036-06-20"], await DatesAsync(client));
        Assert.Contains("73.00", await client.Http.GetStringAsync(Weights));
    }

    [Fact]
    public async Task After_a_break_nothing_in_between_is_missed()
    {
        await using var api = NewApi();
        var client = await api.SignInNewAccountAsync("ola");
        await client.ConnectIntervalsAsync();

        _clock.SetTo("2036-07-02 13:00:00 +02:00");
        await client.Http.GetAsync(Weights);
        await api.WaitForFetchesAsync();

        Assert.Equal((new DateOnly(2036, 5, 21), new DateOnly(2036, 7, 2)), Asked(api).Last());
    }

    [Fact]
    public async Task When_the_service_is_down_the_page_still_opens_and_the_button_says_why()
    {
        await using var api = NewApi();
        var client = await api.SignInNewAccountAsync("ola");
        api.FakeServices.Weights["ola"] = new() { [new(2036, 6, 1)] = 74 };
        await client.ConnectIntervalsAsync();
        api.FakeServices.TakeDown("ola");
        var askedBefore = api.FakeServices.UsedTokens.Count;

        _clock.SetTo("2036-06-20 14:00:00 +02:00");
        Assert.Equal(["2036-06-01"], await DatesAsync(client));
        await api.WaitForFetchesAsync();
        Assert.Equal(["2036-06-01"], await DatesAsync(client));
        await api.WaitForFetchesAsync();
        Assert.Equal(1, api.FakeServices.UsedTokens.Count - askedBefore);

        var refresh = await client.SendAsync(HttpMethod.Post, "/api/connections/intervals/refresh");
        Assert.Equal(HttpStatusCode.BadGateway, refresh.StatusCode);
        Assert.DoesNotContain("internal detail", await refresh.Content.ReadAsStringAsync());

        api.FakeServices.BringBack("ola");
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(HttpMethod.Post, "/api/connections/intervals/refresh")).StatusCode);
    }

    [Fact]
    public async Task A_request_to_wait_is_respected_by_the_page_and_by_the_button()
    {
        await using var api = NewApi();
        var client = await api.SignInNewAccountAsync("ola");
        await client.ConnectIntervalsAsync();
        api.FakeServices.Waits["ola"] = TimeSpan.FromMinutes(20);

        _clock.SetTo("2036-06-20 14:00:00 +02:00");
        await client.Http.GetAsync(Weights);
        await api.WaitForFetchesAsync();
        await client.Http.GetAsync(Weights);
        await api.WaitForFetchesAsync();
        var refresh = await client.SendAsync(HttpMethod.Post, "/api/connections/intervals/refresh");

        Assert.Equal(HttpStatusCode.TooManyRequests, refresh.StatusCode);
        Assert.Contains("service_busy", await refresh.Content.ReadAsStringAsync());
        Assert.InRange(refresh.Headers.RetryAfter!.Delta!.Value.TotalMinutes, 19, 20);
        Assert.Equal(2, Asked(api).Count());

        api.FakeServices.Waits.Clear();
        _clock.SetTo("2036-06-20 14:21:00 +02:00");
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(HttpMethod.Post, "/api/connections/intervals/refresh")).StatusCode);
    }

    [Fact]
    public async Task A_key_that_stops_working_expires_the_connection_and_keeps_the_weights()
    {
        await using var api = NewApi();
        var client = await api.SignInNewAccountAsync("ola");
        api.FakeServices.Weights["ola"] = new() { [new(2036, 6, 1)] = 74 };
        await client.ConnectIntervalsAsync();
        api.FakeServices.Reject("ola");

        _clock.SetTo("2036-06-20 14:00:00 +02:00");
        Assert.Equal(["2036-06-01"], await DatesAsync(client));
        await api.WaitForFetchesAsync();

        Assert.Equal("expired", await StatusAsync(client));
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(HttpMethod.Post, "/api/connections/intervals/refresh")).StatusCode);
    }

    [Fact]
    public async Task A_refused_key_is_not_stored_and_an_accepted_one_is_encrypted_and_never_shown()
    {
        var client = await _api.SignInNewAccountAsync();
        _api.FakeServices.Reject("bad-key");
        var refused = await client.SendAsync(HttpMethod.Put, "/api/connections/intervals", new { apiKey = "bad-key" });
        Assert.Contains("connection_rejected", await refused.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(HttpMethod.Put, "/api/connections/intervals", new { apiKey = "two\nlines" })).StatusCode);
        Assert.Equal("disconnected", await StatusAsync(client));

        await client.ConnectIntervalsAsync();

        Assert.DoesNotContain(client.Name, await client.Http.GetStringAsync("/api/connections"));
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Connections.SingleAsync(c => c.AccountId == client.AccountId);
        Assert.DoesNotContain(client.Name, stored.ProtectedToken);

        await client.SendAsync(HttpMethod.Delete, "/api/connections/intervals");
        Assert.False(await db.Connections.AnyAsync(c => c.AccountId == client.AccountId));
    }

    [Fact]
    public async Task Each_account_imports_and_removes_only_its_own_weights()
    {
        var alice = await _api.SignInNewAccountAsync();
        var bob = await _api.SignInNewAccountAsync();
        await Task.WhenAll(alice.ConnectIntervalsAsync(), bob.ConnectIntervalsAsync());
        const string day = "/api/weights?from=2025-05-12&to=2025-05-12";
        var before = await bob.GetJsonAsync(day);

        Assert.Equal(FakeServices.WeightOf(alice.Name), (await alice.GetJsonAsync(day))[0].GetProperty("kg").GetDecimal());
        Assert.Equal(FakeServices.WeightOf(bob.Name), before[0].GetProperty("kg").GetDecimal());

        await alice.SendAsync(HttpMethod.Post, "/api/connections/intervals/refresh");
        await alice.SendAsync(HttpMethod.Delete, "/api/connections/intervals");

        Assert.Equal(0, (await alice.GetJsonAsync(day)).GetArrayLength());
        Assert.Equal(before.GetRawText(), (await bob.GetJsonAsync(day)).GetRawText());
        Assert.Equal("connected", await StatusAsync(bob));
        Assert.All(_api.FakeServices.UsedTokens.Where(used => used.AccountId == alice.AccountId), used => Assert.Equal(alice.Name, used.Token));
    }

    private BodyStackApi NewApi() => new(fixture.NewDatabase(), _keys.FullName, _clock);

    private static IEnumerable<(DateOnly, DateOnly)> Asked(BodyStackApi api) => api.FakeServices.AskedWeights.Select(asked => (asked.From, asked.To));

    private static async Task<IEnumerable<string?>> DatesAsync(TestClient client)
        => (await client.GetJsonAsync(Weights)).EnumerateArray().Select(w => w.GetProperty("date").GetString()).ToList();

    private static async Task<string?> StatusAsync(TestClient client)
        => (await client.GetJsonAsync("/api/connections")).EnumerateArray()
            .Single(c => c.GetProperty("service").GetString() == "intervals").GetProperty("status").GetString();
}
