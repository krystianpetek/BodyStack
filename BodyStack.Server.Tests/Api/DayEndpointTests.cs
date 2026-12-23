using System.Net;
using System.Text.Json;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class DayEndpointTests(ApiFixture fixture)
{
    private readonly BodyStackApi _api = fixture.Api;

    [Fact]
    public async Task A_day_has_the_shape_the_client_expects_and_its_numbers_add_up()
    {
        var client = await _api.SignInConnectedAccountAsync();
        var energy = FakeServices.EnergyOf(client.Name);

        var day = await client.GetUpToDateAsync("/api/days/2025-05-12");

        Assert.Equal(
            ["date", "state", "missing", "asOf", "eaten", "burned", "sleep", "recentNights", "balance", "updates", "standIn"],
            Names(day));
        Assert.Equal("2025-05-12", day.GetProperty("date").GetString());
        Assert.Equal("complete", day.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, day.GetProperty("asOf").ValueKind);

        var eaten = day.GetProperty("eaten");
        Assert.Equal(["kcal", "protein", "fat", "carbohydrate", "fiber", "sugars", "salt", "meals", "source"], Names(eaten));
        Assert.Equal(["key", "name", "kcal", "items"], Names(eaten.GetProperty("meals")[0]));
        Assert.Equal(["name", "kcal"], Names(eaten.GetProperty("meals")[0].GetProperty("items")[0]));

        var burned = day.GetProperty("burned");
        Assert.Equal(
            ["kcal", "resting", "dailyMovement", "workouts", "inSamples", "inWorkouts", "countedTwice", "overlap",
                "restingPerDay", "restingSeconds", "from", "to", "samples"],
            Names(burned));
        Assert.Equal(["at", "seconds", "kcal", "duringWorkouts"], Names(burned.GetProperty("samples")[0]));
        var workout = burned.GetProperty("workouts")[0];
        Assert.Equal(
            ["id", "type", "startTime", "durationSeconds", "kcal", "wholeKcal", "distanceMeters", "ascentMeters", "avgHeartRate"],
            Names(workout));
        Assert.Equal("2025-05-12T10:00:00+02:00", workout.GetProperty("startTime").GetString());
        Assert.Equal(500, workout.GetProperty("kcal").GetInt32());
        Assert.Equal(energy, burned.GetProperty("dailyMovement").GetInt32());

        var total = burned.GetProperty("resting").GetInt32() + energy + 500;
        Assert.Equal(total, burned.GetProperty("kcal").GetInt32());
        Assert.Equal(energy - total, day.GetProperty("balance").GetInt32());

        var sleep = day.GetProperty("sleep");
        Assert.Equal(
            ["seconds", "nightSeconds", "napSeconds", "minutes", "parts", "awakeOutsideMinutes", "sessions", "avgHrv", "lowestHeartRate"],
            Names(sleep));
        Assert.Equal(["kind", "minutes"], Names(sleep.GetProperty("parts")[0]));
        Assert.Equal(["start", "end", "isNap"], Names(sleep.GetProperty("sessions")[0]));
        Assert.Equal(7, day.GetProperty("recentNights").GetArrayLength());
        Assert.Equal(["date", "seconds", "isFromIntervals"], Names(day.GetProperty("recentNights")[0]));
        Assert.Equal(["checking", "failed", "expired"], Names(day.GetProperty("updates")));
    }

    [Fact]
    public async Task A_month_agrees_with_its_days()
    {
        var client = await _api.SignInConnectedAccountAsync();

        var before = (await client.GetJsonAsync("/api/months/2025-05")).GetProperty("days");
        Assert.All(before.EnumerateArray(), d => Assert.True(d.GetProperty("pending").GetBoolean()));

        await client.RecalculateAsync("2025-05");
        var month = await client.GetJsonAsync("/api/months/2025-05");
        var day = await client.GetUpToDateAsync("/api/days/2025-05-12");

        Assert.Equal(["month", "days", "averages", "updates"], Names(month));
        Assert.Equal(31, month.GetProperty("days").GetArrayLength());
        var inMonth = month.GetProperty("days")[11];
        Assert.Equal(["date", "state", "missing", "pending", "eaten", "eatenSource", "burned", "balance", "runningBalance"], Names(inMonth));
        Assert.Equal("complete", inMonth.GetProperty("state").GetString());
        Assert.False(inMonth.GetProperty("pending").GetBoolean());

        var balance = day.GetProperty("balance").GetInt32();
        Assert.Equal(balance, inMonth.GetProperty("balance").GetInt32());
        Assert.Equal(day.GetProperty("burned").GetProperty("kcal").GetInt32(), inMonth.GetProperty("burned").GetInt32());
        Assert.Equal(balance, month.GetProperty("days")[30].GetProperty("runningBalance").GetInt32());
        Assert.Equal(["watch"], month.GetProperty("days")[0].GetProperty("missing").EnumerateArray().Select(x => x.GetString()));

        var averages = month.GetProperty("averages");
        Assert.Equal(1, averages.GetProperty("days").GetInt32());
        Assert.Equal(balance, averages.GetProperty("balance").GetInt32());
    }

    [Fact]
    public async Task Today_says_until_when_it_counts_and_has_no_balance()
    {
        var client = await _api.SignInConnectedAccountAsync();
        var today = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "Europe/Warsaw");

        var day = await client.GetUpToDateAsync($"/api/days/{today:yyyy-MM-dd}");

        Assert.Equal("current", day.GetProperty("state").GetString());
        Assert.InRange(day.GetProperty("asOf").GetDateTimeOffset(), today.AddMinutes(-1), today.AddMinutes(1));
        Assert.Equal(JsonValueKind.Null, day.GetProperty("balance").ValueKind);
    }

    [Fact]
    public async Task A_month_is_exported_once_all_its_days_were_fetched()
    {
        var client = await _api.SignInConnectedAccountAsync();
        await client.GetUpToDateAsync("/api/days/2025-06-01");

        var early = await client.Http.GetAsync("/api/months/2025-06/export.csv");
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        var problem = JsonDocument.Parse(await early.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("month_incomplete", problem.GetProperty("code").GetString());
        Assert.Equal(29, problem.GetProperty("missingDays").GetArrayLength());

        await client.RecalculateAsync("2025-06");
        var csv = await client.Http.GetStringAsync("/api/months/2025-06/export.csv");
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()).ToList();
        Assert.Equal("date,kcal,protein,fat,carbohydrate,fiber,sugars,salt", lines[0]);
        Assert.Equal(31, lines.Count);
        Assert.Equal($"2025-06-01,{FakeServices.EnergyOf(client.Name)}.0,10.0,10.0,10.0,1.0,1.0,1.0", lines[1]);
    }

    [Fact]
    public async Task The_export_of_the_current_month_ends_today()
    {
        var keys = Directory.CreateTempSubdirectory("bodystack-test-keys");
        await using (var api = new BodyStackApi(fixture.NewDatabase(), keys.FullName, new TestClock("2027-01-03 00:30:00 +01:00")))
        {
            var client = await api.SignInConnectedAccountAsync();
            foreach (var date in new[] { "2027-01-01", "2027-01-02", "2027-01-03" })
            {
                await client.GetUpToDateAsync($"/api/days/{date}");
            }

            // Still 2 January in UTC, but the account's own day counts. The days to come need no meals first.
            var csv = await client.Http.GetStringAsync("/api/months/2027-01/export.csv");

            var dates = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(line => line[..10]);
            Assert.Equal(["2027-01-01", "2027-01-02", "2027-01-03"], dates);
        }

        keys.Delete(recursive: true);
    }

    [Fact]
    public async Task Recalculating_without_service_tries_every_day_and_reports_none_as_ready()
    {
        var client = await _api.SignInConnectedAccountAsync();
        _api.FakeServices.TakeDown(client.Name);

        await using var updates = await client.ListenAsync();
        await client.SendAsync(HttpMethod.Post, "/api/months/2025-02/recalculate");
        var last = await updates.WaitUntilFinishedAsync("2025-02");

        Assert.Equal((28, 28, null), (last.Done, last.Total, last.Error));
        Assert.Empty(updates.DaysReady);
    }

    [Fact]
    public async Task The_tracking_export_leaves_burned_empty_without_watch_data()
    {
        var client = await _api.SignInConnectedAccountAsync();
        await client.RecalculateAsync("2025-05");

        var csv = await client.Http.GetStringAsync("/api/tracking/export?from=2025-05-11&to=2025-05-12&format=csv");
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim().Split(',')).ToList();

        Assert.Equal(["date", "steps", "calories", "burned", "sleep", "bodyweight", "note"], lines[0]);
        Assert.Equal(["2025-05-11", "", $"{FakeServices.EnergyOf(client.Name)}.0", "", "", "", ""], lines[1]);
        Assert.NotEqual("", lines[2][3]);
    }

    [Theory]
    [InlineData("/api/days/12-05-2025")]
    [InlineData("/api/days/2025-02-30")]
    [InlineData("/api/days/0001-01-01")]
    [InlineData("/api/months/2025-13")]
    [InlineData("/api/months/2025-5")]
    [InlineData("/api/tracking/export?from=2020-01-01&to=2025-01-01")]
    public async Task Bad_dates_are_refused(string url)
    {
        var client = await _api.SignInNewAccountAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.Http.GetAsync(url)).StatusCode);
    }

    private static IEnumerable<string> Names(JsonElement element) => element.EnumerateObject().Select(p => p.Name);
}
