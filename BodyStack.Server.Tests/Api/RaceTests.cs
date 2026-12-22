using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using BodyStack.Server.Application.Races;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Tests.Application.Races;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class RaceTests(ApiFixture fixture)
{
    private static readonly string Date = DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd");

    private readonly BodyStackApi _api = fixture.Api;

    [Fact]
    public async Task A_file_becomes_a_race_without_a_single_position()
    {
        var client = await _api.SignInNewAccountAsync();
        var file = GpxReaderTests.Gpx(GpxReaderTests.Points(201, i => 500 + (200 - Math.Abs(200 - (2 * i)))));

        var response = await SendFileAsync(client, file);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        var route = JsonDocument.Parse(text).RootElement;
        Assert.Equal(["distanceMeters", "ascentMeters", "descentMeters", "heights"], route.EnumerateObject().Select(p => p.Name));
        Assert.Equal("[]", await client.Http.GetStringAsync("/api/races"));

        var added = await client.SendAsync(HttpMethod.Post, "/api/races", new
        {
            name = " Bieg na szczyt ",
            date = Date,
            distanceMeters = route.GetProperty("distanceMeters"),
            heights = route.GetProperty("heights"),
        });
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);

        var race = Assert.Single((await client.GetJsonAsync("/api/races")).EnumerateArray());
        Assert.Equal("Bieg na szczyt", race.GetProperty("name").GetString());
        Assert.Equal(route.GetProperty("ascentMeters").GetInt32(), race.GetProperty("ascentMeters").GetInt32());
        Assert.Equal(route.GetProperty("heights").GetArrayLength(), race.GetProperty("heights").GetArrayLength());
    }

    [Fact]
    public async Task Broken_and_huge_files_are_refused_with_a_code()
    {
        var client = await _api.SignInNewAccountAsync();

        Assert.Equal((HttpStatusCode.BadRequest, "gpx_unreadable"), await RefuseAsync("<gpx><trk>"));
        Assert.Equal((HttpStatusCode.BadRequest, "gpx_without_heights"), await RefuseAsync(GpxReaderTests.Gpx(GpxReaderTests.Points(201, _ => null))));
        Assert.Equal((HttpStatusCode.BadRequest, "gpx_wrong_length"), await RefuseAsync(GpxReaderTests.Gpx(GpxReaderTests.Points(3, _ => 5))));
        Assert.Equal((HttpStatusCode.RequestEntityTooLarge, "gpx_too_large"), await RefuseAsync("<gpx>" + new string(' ', GpxReader.MaxBytes)));

        async Task<(HttpStatusCode, string?)> RefuseAsync(string file)
        {
            var response = await SendFileAsync(client, file);
            return (response.StatusCode, await ReadCodeAsync(response));
        }
    }

    [Fact]
    public async Task A_race_that_makes_no_sense_is_refused()
    {
        var client = await _api.SignInNewAccountAsync();
        object[] races =
        [
            new { name = " ", date = Date, distanceMeters = 10_000, ascentMeters = 100 },
            new { name = new string('x', 81), date = Date, distanceMeters = 10_000, ascentMeters = 100 },
            new { name = "x", date = "1900-01-01", distanceMeters = 10_000, ascentMeters = 100 },
            new { name = "x", distanceMeters = 10_000, ascentMeters = 100 },
            new { name = "x", date = Date, distanceMeters = 10, ascentMeters = 100 },
            new { name = "x", date = Date, distanceMeters = 10_000 },
            new { name = "x", date = Date, distanceMeters = 10_000, ascentMeters = -5 },
            new { name = "x", date = Date, distanceMeters = 10_000, heights = new[] { 1, 99_999 } },
        ];

        foreach (var race in races)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(HttpMethod.Post, "/api/races", race)).StatusCode);
        }

        foreach (var query in new[] { "seconds=5", "carbohydrate=-1", "gels=61", "gelGrams=0", "seconds=x", "race=x" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.Http.GetAsync($"/api/races/plan?{query}")).StatusCode);
        }

        Assert.Equal("[]", await client.Http.GetStringAsync("/api/races"));
        Assert.Equal("null", await client.Http.GetStringAsync("/api/races/plan"));
    }

    [Fact]
    public async Task A_plan_is_tried_out_without_being_saved_and_then_saved()
    {
        var client = await _api.SignInConnectedAccountAsync();
        var id = await AddAsync(client);

        var first = await client.GetJsonAsync($"/api/races/plan?race={id}");
        Assert.False(first.GetProperty("isSaved").GetBoolean());
        Assert.Equal(25, first.GetProperty("plan").GetProperty("gelGrams").GetInt32());
        Assert.Equal("published", first.GetProperty("runner").GetProperty("energyFit").GetString());
        Assert.Equal(80, first.GetProperty("runner").GetProperty("kilograms").GetDouble());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("suggested").ValueKind);

        await client.GetJsonAsync($"/api/races/plan?race={id}&seconds=7200&carbohydrate=400&gels=3&gelGrams=30");
        Assert.Equal(first.GetRawText(), (await client.GetJsonAsync($"/api/races/plan?race={id}")).GetRawText());

        var plan = new { seconds = 7200, carbohydrateDayBefore = 400, gels = 3, gelGrams = 30 };
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(HttpMethod.Put, $"/api/races/{id}/plan", plan)).StatusCode);
        var saved = await client.GetJsonAsync("/api/races/plan");
        Assert.True(saved.GetProperty("isSaved").GetBoolean());
        Assert.Equal("""{"seconds":7200,"carbohydrateDayBefore":400,"gels":3,"gelGrams":30}""", saved.GetProperty("plan").GetRawText());
        Assert.Equal(3, saved.GetProperty("estimate").GetProperty("gelsAt").GetArrayLength());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(HttpMethod.Put, $"/api/races/{id}/plan", new { seconds = 7200 })).StatusCode);
    }

    [Fact]
    public async Task Without_a_body_mass_there_is_no_estimate_until_a_weight_is_added()
    {
        var client = await _api.SignInNewAccountAsync();
        await AddAsync(client);

        var plan = await client.GetJsonAsync("/api/races/plan");
        Assert.Equal(JsonValueKind.Null, plan.GetProperty("runner").ValueKind);
        Assert.Equal(JsonValueKind.Null, plan.GetProperty("estimate").ValueKind);

        await client.SendAsync(HttpMethod.Put, $"/api/weights/{DateTime.UtcNow:yyyy-MM-dd}", new { kg = 64.5 });
        plan = await client.GetJsonAsync("/api/races/plan");
        Assert.Equal(64.5, plan.GetProperty("runner").GetProperty("kilograms").GetDouble());
        Assert.True(plan.GetProperty("estimate").GetProperty("start").GetProperty("value").GetInt32() > 200);
    }

    [Fact]
    public async Task Nobody_reaches_the_race_of_another_account()
    {
        var alice = await _api.SignInNewAccountAsync();
        var bob = await _api.SignInNewAccountAsync();
        var id = await AddAsync(alice);
        var before = await alice.Http.GetStringAsync("/api/races/plan");

        var read = await bob.Http.GetAsync($"/api/races/plan?race={id}");
        Assert.Equal((HttpStatusCode.NotFound, "race_not_found"), (read.StatusCode, await ReadCodeAsync(read)));
        var plan = new { seconds = 7200, carbohydrateDayBefore = 400, gels = 3, gelGrams = 30 };
        Assert.Equal(HttpStatusCode.NotFound, (await bob.SendAsync(HttpMethod.Put, $"/api/races/{id}/plan", plan)).StatusCode);
        await bob.SendAsync(HttpMethod.Delete, $"/api/races/{id}");
        Assert.Equal(before, await alice.Http.GetStringAsync("/api/races/plan"));

        await alice.SendAsync(HttpMethod.Delete, $"/api/races/{id}");
        Assert.Equal("[]", await alice.Http.GetStringAsync("/api/races"));
    }

    [Fact]
    public async Task An_account_can_have_only_so_many_races()
    {
        var client = await _api.SignInNewAccountAsync();
        for (var i = 0; i < RaceStore.MaxRaces; i++)
        {
            await AddAsync(client);
        }

        var response = await client.SendAsync(HttpMethod.Post, "/api/races", Sensible);
        Assert.Equal((HttpStatusCode.Conflict, "too_many_races"), (response.StatusCode, await ReadCodeAsync(response)));
    }

    [Fact]
    public async Task The_demo_plans_its_race_from_its_own_runs_and_saves_nothing()
    {
        var visitor = await _api.OpenDemoAsync();

        var race = Assert.Single((await visitor.GetJsonAsync("/api/races")).EnumerateArray());
        Assert.Equal((21_100, 890), (race.GetProperty("distanceMeters").GetInt32(), race.GetProperty("ascentMeters").GetInt32()));
        Assert.Equal("Mountain half marathon", race.GetProperty("name").GetString());
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/races") { Headers = { { "Accept-Language", "pl" } } };
        Assert.Contains("Półmaraton górski", JsonDocument.Parse(
            await (await visitor.Http.SendAsync(request)).Content.ReadAsStringAsync()).RootElement[0].GetProperty("name").GetString());

        var plan = await visitor.GetJsonAsync("/api/races/plan");
        var runner = plan.GetProperty("runner");
        Assert.Equal(("fitted", "fitted"), (runner.GetProperty("energyFit").GetString(), runner.GetProperty("paceFit").GetString()));
        Assert.True(runner.GetProperty("energyRuns").GetInt32() > 100);
        Assert.InRange(runner.GetProperty("kcalPerKilometer").GetDouble(), 72, 78);
        Assert.InRange(runner.GetProperty("maxOxygen").GetInt32(), 45, 56);
        Assert.InRange(plan.GetProperty("suggested").GetProperty("likely").GetInt32(), 9_000, 11_000);

        // The first thing a visitor sees is a plan that needs changing, and a gel or two changes it.
        Assert.NotEqual(JsonValueKind.Null, plan.GetProperty("estimate").GetProperty("runsLow").ValueKind);
        var better = await visitor.GetJsonAsync("/api/races/plan?gels=4&carbohydrate=500");
        Assert.Equal(JsonValueKind.Null, better.GetProperty("estimate").GetProperty("runsLow").ValueKind);

        var id = race.GetProperty("id").GetGuid();
        foreach (var refused in new[]
        {
            await SendFileAsync(visitor, new string('x', GpxReader.MaxBytes + 1)),
            await visitor.SendAsync(HttpMethod.Put, $"/api/races/{id}/plan", new { seconds = 7200, carbohydrateDayBefore = 400, gels = 3, gelGrams = 30 }),
            await visitor.SendAsync(HttpMethod.Delete, $"/api/races/{id}"),
            await visitor.SendAsync(HttpMethod.Post, "/api/races", Sensible),
        })
        {
            Assert.Equal((HttpStatusCode.Forbidden, "demo_read_only"), (refused.StatusCode, await ReadCodeAsync(refused)));
        }

        Assert.Equal(plan.GetProperty("plan").GetRawText(), (await visitor.GetJsonAsync("/api/races/plan")).GetProperty("plan").GetRawText());
    }

    [Fact]
    public async Task Moving_a_slider_is_answered_quickly()
    {
        var visitor = await _api.OpenDemoAsync();
        await visitor.GetJsonAsync("/api/races/plan");

        var time = Stopwatch.StartNew();
        for (var gels = 0; gels < 20; gels++)
        {
            await visitor.GetJsonAsync($"/api/races/plan?gels={gels}");
        }

        Assert.InRange(time.ElapsedMilliseconds / 20.0, 0, 150);
    }

    [Fact]
    public async Task The_database_has_no_place_for_positions()
    {
        using var scope = _api.Services.CreateScope();
        var columns = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .SqlQuery<string>($"""SELECT column_name AS "Value" FROM information_schema.columns WHERE table_name = 'Races'""").ToListAsync();

        Assert.Equal(
            ["AccountId", "AscentMeters", "Date", "DistanceMeters", "Heights", "Id", "Name",
                "Plan_CarbohydrateDayBefore", "Plan_GelGrams", "Plan_Gels", "Plan_Seconds"],
            columns.Order(StringComparer.Ordinal));
    }

    private static object Sensible => new { name = "Bieg", date = Date, distanceMeters = 10_000, ascentMeters = 100 };

    private static async Task<Guid> AddAsync(TestClient client)
    {
        var response = await client.SendAsync(HttpMethod.Post, "/api/races", Sensible);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> SendFileAsync(TestClient client, string file)
        => client.SendAsync(HttpMethod.Post, "/api/races/route", new StringContent(file, Encoding.UTF8, "application/gpx+xml"));

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
        => JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
}
