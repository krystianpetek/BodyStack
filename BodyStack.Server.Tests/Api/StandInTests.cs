using System.Text.Json;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Intervals;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>
/// intervals.icu stands in for Fitatu and Suunto only where they have nothing and cannot answer (ADR 0008). The watch
/// recorded one day, 12 May 2036, and "now" is noon the day after.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class StandInTests(ApiFixture fixture) : IDisposable
{
    private const ConnectionService Fitatu = ConnectionService.Fitatu;
    private const ConnectionService Suunto = ConnectionService.Suunto;
    private const string Yesterday = "/api/days/2036-05-12";
    private const string Today = "/api/days/2036-05-13";
    private const string Month = "/api/months/2036-05";

    private static readonly DateOnly Day = new(2036, 5, 12);

    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");
    private readonly TestClock _clock = new("2036-05-13 12:00:00 +02:00");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task With_both_sources_only_the_meals_count()
    {
        await using var api = NewApi();
        var client = await SignInAsync(api, fitatu: true, suunto: true);

        var day = await client.GetUpToDateAsync(Yesterday);
        var eaten = day.GetProperty("eaten");

        Assert.Equal(("fitatu", FakeServices.EnergyOf(client.Name)), (Text(eaten, "source"), eaten.GetProperty("kcal").GetInt32()));
        Assert.Equal(10, eaten.GetProperty("protein").GetDecimal());
        Assert.Equal(JsonValueKind.Null, day.GetProperty("standIn").ValueKind);
        Assert.Equal((FakeServices.EnergyOf(client.Name), "fitatu"), await MonthDayAsync(client));
    }

    [Fact]
    public async Task Without_Fitatu_the_total_makes_a_day_complete_everywhere_and_says_where_it_is_from()
    {
        await using var api = NewApi();
        var client = await SignInAsync(api, fitatu: false, suunto: true);

        var day = await client.GetUpToDateAsync(Yesterday);
        var eaten = day.GetProperty("eaten");

        Assert.Equal(("complete", 0), (Text(day, "state"), day.GetProperty("missing").GetArrayLength()));
        Assert.Equal(("intervals", 2150, 0), (Text(eaten, "source"), eaten.GetProperty("kcal").GetInt32(), eaten.GetProperty("meals").GetArrayLength()));
        Assert.Equal((120.5m, JsonValueKind.Null, JsonValueKind.Null), (eaten.GetProperty("protein").GetDecimal(), eaten.GetProperty("fat").ValueKind, eaten.GetProperty("fiber").ValueKind));
        Assert.Equal(2150 - day.GetProperty("burned").GetProperty("kcal").GetInt32(), day.GetProperty("balance").GetInt32());

        Assert.Equal((2150, "intervals"), await MonthDayAsync(client));
        var year = await client.GetJsonAsync("/api/year?year=2036");
        Assert.Equal(1, year.GetProperty("summary").GetProperty("complete").GetInt32());
        Assert.Equal(1, year.GetProperty("summary").GetProperty("eatenFromIntervals").GetInt32());
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.Http.GetAsync("/api/checks/watch")).StatusCode);
    }

    [Fact]
    public async Task An_absent_or_zero_value_is_missing_and_not_a_day_without_food()
    {
        await using var api = NewApi();
        var client = await SignInAsync(api, fitatu: false, suunto: true, days: [new() { Date = Day, Hrv = 60 }]);

        var day = await client.GetUpToDateAsync(Yesterday);

        Assert.Equal(JsonValueKind.Null, day.GetProperty("eaten").ValueKind);
        Assert.Equal(["meals"], Missing(day));
        Assert.Equal((null, null), await MonthDayAsync(client));
    }

    [Fact]
    public async Task A_slow_Fitatu_is_waited_for_and_a_failed_one_is_stood_in_for_until_it_is_back()
    {
        await using var api = NewApi(TimeSpan.FromMilliseconds(500));
        var client = await SignInAsync(api, fitatu: true, suunto: true);
        await client.GetUpToDateAsync(Today);
        api.FakeServices.Hold(client.Name, Fitatu);

        // The first answer may still come, so nothing else is shown in the meantime.
        var day = await client.GetJsonAsync(Yesterday);
        Assert.Contains("meals", Updates(day, "checking"));
        Assert.Equal((JsonValueKind.Null, 0), (day.GetProperty("eaten").ValueKind, Missing(day).Count));

        day = await client.GetUpToDateAsync(Yesterday);
        Assert.Contains("meals", Updates(day, "failed"));
        Assert.Equal(("intervals", "complete"), (Text(day.GetProperty("eaten"), "source"), Text(day, "state")));
        Assert.Equal((2150, "intervals"), await MonthDayAsync(client));

        // The next attempt must not make the page change back and forth.
        await client.SendAsync(HttpMethod.Post, "/api/connections/retry");
        day = await client.GetJsonAsync(Yesterday);
        Assert.Contains("meals", Updates(day, "checking"));
        Assert.Equal("intervals", Text(day.GetProperty("eaten"), "source"));

        api.FakeServices.LetGo(client.Name, Fitatu);
        day = await client.GetUpToDateAsync(Yesterday);
        Assert.Equal(("fitatu", FakeServices.EnergyOf(client.Name)), (Text(day.GetProperty("eaten"), "source"), day.GetProperty("eaten").GetProperty("kcal").GetInt32()));
        Assert.Equal((FakeServices.EnergyOf(client.Name), "fitatu"), await MonthDayAsync(client));
    }

    [Fact]
    public async Task Stored_meals_win_when_Fitatu_fails_and_meals_replace_the_total_after_connecting()
    {
        await using var api = NewApi();
        var client = await SignInAsync(api, fitatu: false, suunto: true);
        Assert.Equal("intervals", Text((await client.GetUpToDateAsync(Yesterday)).GetProperty("eaten"), "source"));

        await client.ConnectFitatuAsync();
        Assert.Equal("fitatu", Text((await client.GetUpToDateAsync(Yesterday)).GetProperty("eaten"), "source"));

        _clock.SetTo("2036-05-13 15:00:00 +02:00");
        api.FakeServices.TakeDown(client.Name);
        var day = await client.GetUpToDateAsync(Yesterday);
        Assert.Contains("meals", Updates(day, "failed"));
        Assert.Equal("fitatu", Text(day.GetProperty("eaten"), "source"));
    }

    [Fact]
    public async Task A_total_from_before_the_day_ended_gives_no_balance_until_it_is_fetched_again()
    {
        await using var api = NewApi();
        var client = await SignInAsync(api, fitatu: false, suunto: true, days: [new() { Date = Day.AddDays(1), Kilocalories = 900 }]);
        Assert.Equal(900, (await client.GetUpToDateAsync(Today)).GetProperty("eaten").GetProperty("kcal").GetInt32());

        _clock.SetTo("2036-05-14 08:00:00 +02:00");
        api.FakeServices.OtherDays[client.Name] = [new() { Date = Day.AddDays(1), Kilocalories = 2400 }];
        api.FakeServices.Hold(client.Name, ConnectionService.Intervals);
        var day = await client.GetJsonAsync(Today);
        Assert.Equal(("incomplete", 900), (Text(day, "state"), day.GetProperty("eaten").GetProperty("kcal").GetInt32()));
        Assert.Contains("intervals", Updates(day, "checking"));

        api.FakeServices.LetGo(client.Name, ConnectionService.Intervals);
        day = await client.GetUpToDateAsync(Today);
        Assert.Equal(("complete", 2400), (Text(day, "state"), day.GetProperty("eaten").GetProperty("kcal").GetInt32()));
    }

    [Fact]
    public async Task Without_the_watch_a_day_shows_workouts_and_the_night_but_has_no_balance()
    {
        await using var api = NewApi();
        var client = await SignInAsync(api, fitatu: true, suunto: false);

        var day = await client.GetUpToDateAsync(Yesterday);

        Assert.Equal(("incomplete", JsonValueKind.Null, JsonValueKind.Null), (Text(day, "state"), day.GetProperty("balance").ValueKind, day.GetProperty("burned").ValueKind));
        Assert.Equal(["watch"], Missing(day));
        Assert.Equal(["evening", "morning"], WorkoutsOf(day).Order());
        var night = day.GetProperty("standIn").GetProperty("night");
        Assert.Equal((25200, 61, 47), (night.GetProperty("seconds").GetInt32(), night.GetProperty("hrv").GetInt32(), night.GetProperty("restingHeartRate").GetInt32()));
        Assert.Equal(JsonValueKind.Null, day.GetProperty("sleep").ValueKind);
        var last = day.GetProperty("recentNights").EnumerateArray().Last();
        Assert.Equal((25200, true), (last.GetProperty("seconds").GetInt32(), last.GetProperty("isFromIntervals").GetBoolean()));
    }

    [Fact]
    public async Task A_working_watch_leaves_no_room_for_a_second_night_or_workout()
    {
        await using var api = NewApi();
        var client = await SignInAsync(api, fitatu: true, suunto: true);

        var day = await client.GetUpToDateAsync(Yesterday);

        Assert.Equal(JsonValueKind.Null, day.GetProperty("standIn").ValueKind);
        Assert.Equal(1, day.GetProperty("burned").GetProperty("workouts").GetArrayLength());
        Assert.False(day.GetProperty("recentNights").EnumerateArray().Last().GetProperty("isFromIntervals").GetBoolean());

        // Nor does one that is only slow.
        _clock.SetTo("2036-05-13 15:00:00 +02:00");
        api.FakeServices.Hold(client.Name, Suunto);
        Assert.Equal(JsonValueKind.Null, (await client.GetJsonAsync(Today)).GetProperty("standIn").ValueKind);
        api.FakeServices.LetGo(client.Name, Suunto);
    }

    [Fact]
    public async Task A_workout_in_both_sources_shows_once()
    {
        // The watch was last heard of right after the morning workout, which it had sent by then.
        _clock.SetTo("2036-05-12 13:00:00 +02:00");
        await using var api = NewApi();
        var client = await SignInAsync(api, fitatu: true, suunto: true);
        await client.GetUpToDateAsync(Yesterday);
        api.FakeServices.Reject(client.Name);
        _clock.SetTo("2036-05-13 12:00:00 +02:00");
        await client.GetUpToDateAsync(Yesterday);

        var day = await client.GetUpToDateAsync(Yesterday);

        Assert.Equal(JsonValueKind.Null, day.GetProperty("balance").ValueKind);
        Assert.Equal([$"workout-of-{client.Name}", "evening"], WorkoutsOf(day));
        Assert.Equal([false, true], Workouts(day).Select(workout => workout.GetProperty("isFromIntervals").GetBoolean()));

        // The night came from the watch, so there is no second one.
        Assert.Equal(JsonValueKind.Object, day.GetProperty("sleep").ValueKind);
        Assert.Equal(JsonValueKind.Null, day.GetProperty("standIn").GetProperty("night").ValueKind);
    }

    [Fact]
    public async Task Trouble_with_one_kind_keeps_the_others_and_the_connection()
    {
        await using var api = NewApi();
        api.FakeServices.RefusedKinds[IntervalsKind.Workouts] = true;
        var client = await SignInAsync(api, fitatu: false, suunto: false);
        api.FakeServices.PlannedRaces[client.Name] = [new() { Id = "7", Name = "Maraton", Date = new(2036, 9, 1) }];

        Assert.Equal(2150, (await client.GetUpToDateAsync(Yesterday)).GetProperty("eaten").GetProperty("kcal").GetInt32());
        var connection = await IntervalsAsync(client);
        Assert.Equal("connected", Text(connection, "status"));
        Assert.Equal(["weight", "eaten", "sleep", "hrv", "restingHeartRate"], Arrived(connection));

        api.FakeServices.RefusedKinds.Clear();
        _clock.SetTo("2036-05-13 13:30:00 +02:00");
        await IntervalsAsync(client);
        await api.WaitForFetchesAsync();
        Assert.Equal(["weight", "eaten", "sleep", "hrv", "restingHeartRate", "workouts", "races"], Arrived(await IntervalsAsync(client)));

        await client.SendAsync(HttpMethod.Delete, "/api/connections/intervals");
        Assert.Equal(["meals", "watch"], Missing(await client.GetUpToDateAsync(Yesterday)));
        Assert.Equal(JsonValueKind.Null, (await IntervalsAsync(client)).GetProperty("arrived").ValueKind);
    }

    [Fact]
    public async Task Another_account_never_sees_what_stands_in()
    {
        await using var api = NewApi();
        await SignInAsync(api, fitatu: false, suunto: false);
        var other = await api.SignInNewAccountAsync();

        var day = await other.GetUpToDateAsync(Yesterday);

        Assert.Equal(["meals", "watch"], Missing(day));
        Assert.Equal(JsonValueKind.Null, day.GetProperty("standIn").ValueKind);
    }

    private async Task<TestClient> SignInAsync(BodyStackApi api, bool fitatu, bool suunto, List<IntervalsDay>? days = null)
    {
        var client = await api.SignInNewAccountAsync();
        api.FakeServices.OtherDays[client.Name] = days
            ?? [new() { Date = Day, Kilocalories = 2150, Protein = 120.5m, SleepSeconds = 25200, Hrv = 61, RestingHeartRate = 47 }];

        // The first one is the same run as on the watch, by a clock that is a little off.
        var morning = new DateTimeOffset(2036, 5, 12, 8, 1, 30, TimeSpan.Zero);
        api.FakeServices.OtherWorkouts[client.Name] =
        [
            new() { Id = "morning", Type = "running", StartedAt = morning, DurationSeconds = 3500, Kilocalories = 510 },
            new() { Id = "morning-again", Type = "running", StartedAt = morning, DurationSeconds = 3400, Kilocalories = 505 },
            new() { Id = "evening", Type = "gym", StartedAt = morning.AddHours(9), DurationSeconds = 1800 },
        ];
        if (fitatu)
        {
            await client.ConnectFitatuAsync();
        }

        if (suunto)
        {
            await client.ConnectSuuntoAsync();
        }

        await client.ConnectIntervalsAsync();
        return client;
    }

    private BodyStackApi NewApi(TimeSpan? limit = null) => new(fixture.NewDatabase(), _keys.FullName, _clock)
    {
        FakeServices = new FakeServices { WatchDay = Day, HasSecondMorning = true },
        ConfigureServices = services => services.Configure<FetchOptions>(options => options.MealsLimit = limit ?? options.MealsLimit),
    };

    private static async Task<(int? Eaten, string? Source)> MonthDayAsync(TestClient client)
    {
        var day = (await client.GetUpToDateAsync(Month)).GetProperty("days").EnumerateArray().Single(day => Text(day, "date") == "2036-05-12");
        return (day.GetProperty("eaten").ValueKind == JsonValueKind.Null ? null : day.GetProperty("eaten").GetInt32(), Text(day, "eatenSource"));
    }

    private static async Task<JsonElement> IntervalsAsync(TestClient client)
        => (await client.GetJsonAsync("/api/connections")).EnumerateArray().Single(connection => Text(connection, "service") == "intervals");

    private static List<string?> Arrived(JsonElement connection) => Texts(connection.GetProperty("arrived"));

    private static List<string?> Missing(JsonElement day) => Texts(day.GetProperty("missing"));

    private static List<string?> Updates(JsonElement day, string kind) => Texts(day.GetProperty("updates").GetProperty(kind));

    private static IEnumerable<JsonElement> Workouts(JsonElement day) => day.GetProperty("standIn").GetProperty("workouts").EnumerateArray();

    private static List<string?> WorkoutsOf(JsonElement day) => Workouts(day).Select(workout => Text(workout, "id")).ToList();

    private static List<string?> Texts(JsonElement list) => list.EnumerateArray().Select(item => item.GetString()).ToList();

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();
}
