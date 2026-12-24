using System.Net;
using System.Text.Json;
using BodyStack.Server.Domain.Intervals;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>Races in the calendar of intervals.icu are offered, and never change what the person has.</summary>
[Collection(ApiCollection.Name)]
public sealed class PlannedRaceTests(ApiFixture fixture) : IDisposable
{
    private const string Planned = "/api/races/planned";

    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");
    private readonly TestClock _clock = new("2036-05-13 12:00:00 +02:00");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task A_planned_race_starts_a_plan_with_its_target_time_and_then_shows_once()
    {
        await using var api = NewApi();
        var client = await SignInAsync(api, new PlannedRace { Id = "7", Name = "Maraton", Date = new(2036, 9, 1), DistanceMeters = 42195, TargetSeconds = 13500 });
        var planned = Assert.Single(await PlannedAsync(client));
        Assert.Equal(("Maraton", "2036-09-01", 42195, 13500), (Text(planned, "name"), Text(planned, "date"), planned.GetProperty("distanceMeters").GetInt32(), planned.GetProperty("targetSeconds").GetInt32()));
        Assert.Equal((null, null), (Text(planned, "raceId"), Text(planned, "suggestedRaceId")));

        var race = await AddAsync(client, "Maraton", "2036-09-01", 42195, plannedId: "7");

        Assert.Equal(race, Text(Assert.Single(await PlannedAsync(client)), "raceId"));
        var plan = await client.GetJsonAsync($"/api/races/plan?race={race}");
        Assert.Equal((13500, 13500, false), (plan.GetProperty("plan").GetProperty("seconds").GetInt32(), plan.GetProperty("targetSeconds").GetInt32(), plan.GetProperty("isSaved").GetBoolean()));

        // Once the person has saved a time, it is theirs.
        await SavePlanAsync(client, race, 14400);
        plan = await client.GetJsonAsync($"/api/races/plan?race={race}");
        Assert.Equal((14400, true), (plan.GetProperty("plan").GetProperty("seconds").GetInt32(), plan.GetProperty("isSaved").GetBoolean()));
    }

    [Fact]
    public async Task A_race_that_was_moved_or_deleted_there_keeps_its_day_and_its_plan_here()
    {
        await using var api = NewApi();
        var client = await SignInAsync(api, new PlannedRace { Id = "7", Name = "Maraton", Date = new(2036, 9, 1), DistanceMeters = 42195 });
        var race = await AddAsync(client, "Mój maraton", "2036-09-01", 42500, plannedId: "7");
        await SavePlanAsync(client, race, 14400);
        var before = await RaceAndPlanAsync(client, race);

        await ChangeAsync(api, client, "2036-05-13 14:00:00 +02:00", new PlannedRace { Id = "7", Name = "Other name", Date = new(2036, 9, 8), DistanceMeters = 21097, TargetSeconds = 60 });

        Assert.Equal(before, await RaceAndPlanAsync(client, race));
        var planned = Assert.Single(await PlannedAsync(client));
        Assert.Equal((race, "2036-09-08"), (Text(planned, "raceId"), Text(planned, "date")));

        // Only when the person asks for it, and then nothing but the day.
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(HttpMethod.Post, $"{Planned}/7/use-date")).StatusCode);
        Assert.Equal(before.Replace("2036-09-01", "2036-09-08"), await RaceAndPlanAsync(client, race));

        await ChangeAsync(api, client, "2036-05-13 16:00:00 +02:00");
        Assert.Empty(await PlannedAsync(client));
        Assert.Equal(before.Replace("2036-09-01", "2036-09-08"), await RaceAndPlanAsync(client, race));

        await client.SendAsync(HttpMethod.Delete, "/api/connections/intervals");
        Assert.Equal(before.Replace("2036-09-01", "2036-09-08"), await RaceAndPlanAsync(client, race));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_same_race_entered_by_hand_is_suggested_and_the_persons_answer_is_remembered(bool isSame)
    {
        await using var api = NewApi();
        var client = await SignInAsync(api);
        var race = await AddAsync(client, "Półmaraton", "2036-09-02", 21000);
        await AddAsync(client, "Something else", "2036-10-02", 21000);
        var planned = new PlannedRace { Id = "7", Name = "Half marathon", Date = new(2036, 9, 1), DistanceMeters = 21097 };
        await ChangeAsync(api, client, "2036-05-13 14:00:00 +02:00", planned);

        var offered = Assert.Single(await PlannedAsync(client));
        Assert.Equal((null, race), (Text(offered, "raceId"), Text(offered, "suggestedRaceId")));

        await client.SendAsync(HttpMethod.Put, $"{Planned}/7/race", new { raceId = isSame ? race : null });
        await ChangeAsync(api, client, "2036-05-13 16:00:00 +02:00", planned with { Name = "Renamed" });

        offered = Assert.Single(await PlannedAsync(client));
        Assert.Equal(("Renamed", isSame ? race : null, null), (Text(offered, "name"), Text(offered, "raceId"), Text(offered, "suggestedRaceId")));

        // A pair ends with the race of the person's own, and the planned one is free again.
        await client.SendAsync(HttpMethod.Delete, $"/api/races/{race}");
        Assert.Null(Text(Assert.Single(await PlannedAsync(client)), "raceId"));
    }

    [Fact]
    public async Task Nobody_can_touch_the_races_of_others()
    {
        await using var api = NewApi();
        var alice = await SignInAsync(api, new PlannedRace { Id = "7", Name = "Maraton", Date = new(2036, 9, 1) });
        var race = await AddAsync(alice, "Maraton", "2036-09-01", 42195, plannedId: "7");
        var bob = await SignInAsync(api, new PlannedRace { Id = "8", Name = "Bieg", Date = new(2036, 9, 1) });

        Assert.Equal(HttpStatusCode.NotFound, (await bob.SendAsync(HttpMethod.Put, $"{Planned}/8/race", new { raceId = race })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.SendAsync(HttpMethod.Put, $"{Planned}/7/race", new { raceId = (string?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.SendAsync(HttpMethod.Post, $"{Planned}/7/use-date")).StatusCode);
        Assert.Equal(race, Text(Assert.Single(await PlannedAsync(alice)), "raceId"));
        Assert.Equal("Bieg", Text(Assert.Single(await PlannedAsync(bob)), "name"));
    }

    private BodyStackApi NewApi() => new(fixture.NewDatabase(), _keys.FullName, _clock);

    private static async Task<TestClient> SignInAsync(BodyStackApi api, params PlannedRace[] races)
    {
        var client = await api.SignInNewAccountAsync();
        api.FakeServices.PlannedRaces[client.Name] = [.. races];
        await client.ConnectIntervalsAsync();
        return client;
    }

    /// <summary>Changes the calendar there, and lets the app notice.</summary>
    private async Task ChangeAsync(BodyStackApi api, TestClient client, string time, params PlannedRace[] races)
    {
        api.FakeServices.PlannedRaces[client.Name] = [.. races];
        _clock.SetTo(time);
        await client.GetUpToDateAsync(Planned);
    }

    private static async Task<List<JsonElement>> PlannedAsync(TestClient client)
        => (await client.GetUpToDateAsync(Planned)).GetProperty("races").EnumerateArray().ToList();

    private static async Task<string> AddAsync(TestClient client, string name, string date, double distanceMeters, string? plannedId = null)
    {
        var added = await client.SendAsync(HttpMethod.Post, "/api/races", new { name, date, distanceMeters, ascentMeters = 80, plannedId });
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        return Text(JsonDocument.Parse(await added.Content.ReadAsStringAsync()).RootElement, "id")!;
    }

    private static async Task SavePlanAsync(TestClient client, string race, int seconds)
        => Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.SendAsync(HttpMethod.Put, $"/api/races/{race}/plan", new { seconds, carbohydrateDayBefore = 410, gels = 4, gelGrams = 30 })).StatusCode);

    private static async Task<string> RaceAndPlanAsync(TestClient client, string race)
    {
        var stored = (await client.GetJsonAsync("/api/races")).EnumerateArray().Single(r => Text(r, "id") == race);
        var plan = await client.GetJsonAsync($"/api/races/plan?race={race}");
        return stored.GetRawText() + plan.GetProperty("plan").GetRawText() + plan.GetProperty("isSaved").GetRawText();
    }

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();
}
