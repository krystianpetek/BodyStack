using System.Net;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Realtime;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>One account can never read, change, export or listen to another account's data.</summary>
[Collection(ApiCollection.Name)]
public sealed class SeparationTests(ApiFixture fixture)
{
    /// <summary>Every endpoint that answers with an account's data.</summary>
    private static readonly string[] Reads =
    [
        CheckNights,
        CheckWatch,
        "/api/connections/",
        "/api/days/{date}",
        "/api/days/{date}/export.csv",
        "/api/months/{month}",
        "/api/months/{month}/export.csv",
        "/api/races/",
        "/api/races/plan",
        "/api/races/planned",
        "/api/tracking/export",
        "/api/tracking/export-weekly",
        "/api/weights/",
        "/api/year",
        HistoryImport,
    ];

    /// <summary>Says nothing personal until an import runs, so <see cref="HistoryImportTests"/> covers it.</summary>
    private const string HistoryImport = "/api/history-import/";

    /// <summary>These ask about the last weeks and months, so <see cref="CheckTests"/> covers them.</summary>
    private const string CheckNights = "/api/checks/nights";

    private const string CheckWatch = "/api/checks/watch";

    private const string Range = "?from=2025-05-12&to=2025-05-12";

    private readonly BodyStackApi _api = fixture.Api;

    [Fact]
    public void Every_endpoint_that_reads_data_is_covered_here()
    {
        // When this fails, a new endpoint needs to be added to the list above.
        var reads = ApiEndpoint.AllOf(_api).Where(e => e.Method == "GET" && !e.IsOpen).Select(e => e.Pattern);

        Assert.Equal(Reads.Order(), reads.Order());
    }

    [Fact]
    public async Task Each_account_reads_and_exports_only_its_own_data()
    {
        var alice = await _api.SignInConnectedAccountAsync();
        var bob = await _api.SignInConnectedAccountAsync();
        Assert.NotEqual(FakeServices.EnergyOf(alice.Name), FakeServices.EnergyOf(bob.Name));
        await Task.WhenAll(alice.RecalculateAsync("2025-05"), bob.RecalculateAsync("2025-05"));
        foreach (var person in new[] { alice, bob })
        {
            _api.FakeServices.PlannedRaces[person.Name] = [new() { Id = "1", Name = $"Planned by {person.Name}", Date = new(2099, 7, 1) }];
            await person.ConnectIntervalsAsync();
        }

        await alice.SendAsync(HttpMethod.Put, "/api/weights/2025-05-12", new { kg = 61.5 });
        await bob.SendAsync(HttpMethod.Put, "/api/weights/2025-05-12", new { kg = 82.5 });

        // Each would see the other's name, weight or distance if anything was shared.
        await alice.SendAsync(HttpMethod.Post, "/api/races", new { name = $"Race of {alice.Name}", date = "2099-06-01", distanceMeters = 10_000, ascentMeters = 100 });
        await bob.SendAsync(HttpMethod.Post, "/api/races", new { name = $"Race of {bob.Name}", date = "2099-06-01", distanceMeters = 21_000, ascentMeters = 100 });

        foreach (var pattern in Reads.Except(["/api/connections/", HistoryImport, CheckNights, CheckWatch]))
        {
            // Twice each and interleaved, so an answer cached for one account would show up for the other.
            var url = ApiEndpoint.FillIn(pattern) + (pattern.Contains('{') ? "" : pattern == "/api/year" ? "?year=2025" : Range);
            var first = (Alice: await ReadAsync(alice, url), Bob: await ReadAsync(bob, url));
            var second = (Alice: await ReadAsync(alice, url), Bob: await ReadAsync(bob, url));

            Assert.Equal(first, second);
            Assert.True(first.Alice != first.Bob, $"{url} gave both accounts the same answer");
            Assert.DoesNotContain(bob.Name, first.Alice);
            Assert.DoesNotContain(alice.Name, first.Bob);
        }

        Assert.Contains($"Porridge of {alice.Name}", await ReadAsync(alice, "/api/days/2025-05-12"));
        Assert.Contains($"workout-of-{bob.Name}", await ReadAsync(bob, "/api/days/2025-05-12"));
    }

    [Fact]
    public async Task An_account_without_connections_sees_nothing_of_the_others()
    {
        var alice = await _api.SignInConnectedAccountAsync();
        await alice.RecalculateAsync("2025-05");
        var newcomer = await _api.SignInNewAccountAsync();

        Assert.Equal(("disconnected", "disconnected"), await newcomer.GetConnectionsAsync());

        var day = await newcomer.GetUpToDateAsync("/api/days/2025-05-12");
        Assert.Equal("incomplete", day.GetProperty("state").GetString());
        Assert.Equal(["meals", "watch"], day.GetProperty("missing").EnumerateArray().Select(x => x.GetString()));

        var month = await newcomer.GetJsonAsync("/api/months/2025-05");
        Assert.All(month.GetProperty("days").EnumerateArray(), d => Assert.Equal("null", d.GetProperty("eaten").GetRawText()));

        foreach (var url in new[] { "/api/days/2025-05-12/export.csv", "/api/months/2025-05/export.csv" })
        {
            Assert.Equal(HttpStatusCode.Conflict, (await newcomer.Http.GetAsync(url)).StatusCode);
        }
    }

    [Fact]
    public async Task Changing_one_accounts_connections_leaves_the_other_account_alone()
    {
        var alice = await _api.SignInConnectedAccountAsync();
        var bob = await _api.SignInConnectedAccountAsync();
        await bob.RecalculateAsync("2025-05");
        var before = await ReadAsync(bob, "/api/months/2025-05");

        await alice.SendAsync(HttpMethod.Delete, "/api/connections/fitatu");
        await alice.SendAsync(HttpMethod.Delete, "/api/connections/suunto");
        await alice.SendAsync(HttpMethod.Post, "/api/account/sign-out");

        Assert.Equal(("connected", "connected"), await bob.GetConnectionsAsync());
        Assert.Equal(before, await ReadAsync(bob, "/api/months/2025-05"));
    }

    [Fact]
    public async Task Recalculating_uses_and_changes_only_the_accounts_own_data()
    {
        var alice = await _api.SignInConnectedAccountAsync();
        var bob = await _api.SignInConnectedAccountAsync();

        await alice.RecalculateAsync("2025-06");

        Assert.Equal(0, await CountPendingDaysAsync(alice, "2025-06"));
        Assert.Equal(30, await CountPendingDaysAsync(bob, "2025-06"));
        Assert.All(
            _api.FakeServices.UsedTokens.Where(used => used.AccountId == alice.AccountId),
            used => Assert.StartsWith(alice.Name, used.Token));
    }

    [Fact]
    public async Task Live_updates_reach_only_the_account_they_are_about()
    {
        var alice = await _api.SignInConnectedAccountAsync();
        var bob = await _api.SignInConnectedAccountAsync();
        await using var aliceUpdates = await alice.ListenAsync();
        await using var bobUpdates = await bob.ListenAsync();

        await alice.GetUpToDateAsync("/api/days/2025-04-12");
        await alice.SendAsync(HttpMethod.Post, "/api/months/2025-05/recalculate");
        await aliceUpdates.WaitUntilFinishedAsync("2025-05");

        // Bob's own job runs after Alice's, so once it is done anything of hers would have arrived.
        await bob.SendAsync(HttpMethod.Post, "/api/months/2025-06/recalculate");
        await bobUpdates.WaitUntilFinishedAsync("2025-06");

        Assert.Contains(new FetchEnded(DataSource.Meals, new(2025, 4, 12)), aliceUpdates.Fetched);
        Assert.Contains(new FetchEnded(DataSource.Watch, null), aliceUpdates.Fetched);
        Assert.Empty(bobUpdates.Fetched);
        Assert.All(aliceUpdates.Progress, p => Assert.Equal("2025-05", p.Month));
        Assert.All(bobUpdates.Progress, p => Assert.Equal("2025-06", p.Month));
        Assert.Equal(31, aliceUpdates.DaysReady.Count);
        Assert.All(bobUpdates.DaysReady, date => Assert.Equal(6, date.Month));
    }

    [Theory]
    [InlineData("JoinUserGroup")]
    [InlineData("SendProgressToUserGroup")]
    [InlineData("Progress")]
    public async Task Clients_cannot_call_anything_on_the_hub(string method)
    {
        var client = await _api.SignInNewAccountAsync();
        await using var updates = await client.ListenAsync();

        var error = await Assert.ThrowsAnyAsync<Exception>(() => updates.Connection.InvokeAsync(method, "someone-else"));

        Assert.Contains("Method does not exist", error.Message);
    }

    private static async Task<int> CountPendingDaysAsync(TestClient client, string month)
        => (await client.GetJsonAsync($"/api/months/{month}")).GetProperty("days").EnumerateArray()
            .Count(day => day.GetProperty("pending").GetBoolean());

    private static async Task<string> ReadAsync(TestClient client, string url)
    {
        if (url.StartsWith("/api/days/") && !url.Contains("export"))
        {
            await client.GetUpToDateAsync(url);
        }

        var response = await client.Http.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{url} answered {(int)response.StatusCode}: {body}");
        return body;
    }
}
