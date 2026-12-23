using System.Diagnostics;
using System.Net;
using System.Text.Json;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Imports;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>Nobody waits for Fitatu or Suunto. The watch recorded one day, 12 May 2036, and "now" is noon the day after.</summary>
[Collection(ApiCollection.Name)]
public sealed class SlowServicesTests(ApiFixture fixture) : IDisposable
{
    private const ConnectionService Fitatu = ConnectionService.Fitatu;
    private const ConnectionService Suunto = ConnectionService.Suunto;
    private const string Yesterday = "/api/days/2036-05-12";
    private const string Today = "/api/days/2036-05-13";

    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");
    private readonly string _database = fixture.NewDatabase();
    private readonly TestClock _clock = new("2036-05-13 12:00:00 +02:00");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task A_day_opened_before_is_there_at_once_while_newer_data_is_fetched()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        await client.GetUpToDateAsync(Today);
        var before = await client.GetUpToDateAsync(Yesterday);
        Assert.Equal("complete", State(before));

        _clock.SetTo("2036-05-13 15:00:00 +02:00");
        api.FakeServices.Hold(client.Name, Fitatu);
        api.FakeServices.Hold(client.Name, Suunto);

        var time = Stopwatch.StartNew();
        var yesterday = await client.GetJsonAsync(Yesterday);
        var today = await client.GetJsonAsync(Today);
        Assert.InRange(time.Elapsed.TotalSeconds, 0, 1);

        Assert.Equal(["meals", "watch"], Updates(yesterday, "checking"));
        Assert.Equal("complete", State(yesterday));
        Assert.Equal(before.GetProperty("balance").GetInt32(), yesterday.GetProperty("balance").GetInt32());

        // Today counts until the watch was last asked, and says so.
        Assert.Equal(["meals", "watch"], Updates(today, "checking"));
        Assert.Equal(JsonValueKind.Object, today.GetProperty("burned").ValueKind);
        Assert.InRange(today.GetProperty("asOf").GetDateTimeOffset(), At("2036-05-13 12:00"), At("2036-05-13 12:01"));

        LetGo(api, client);
        today = await client.GetUpToDateAsync(Today);
        Assert.InRange(today.GetProperty("asOf").GetDateTimeOffset(), At("2036-05-13 15:00"), At("2036-05-13 15:01"));
    }

    [Theory]
    [InlineData(ConnectionService.Suunto, "watch", "eaten", "burned")]
    [InlineData(ConnectionService.Fitatu, "meals", "burned", "eaten")]
    public async Task One_half_does_not_wait_for_the_other(ConnectionService slow, string checking, string there, string absent)
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.Hold(client.Name, slow);

        var day = await UntilAsync(client, Yesterday, day => Updates(day, "checking").Count == 1);

        Assert.Equal([checking], Updates(day, "checking"));
        Assert.Equal(JsonValueKind.Object, day.GetProperty(there).ValueKind);
        Assert.Equal(JsonValueKind.Null, day.GetProperty(absent).ValueKind);

        // On its way is not missing, and half a day has no balance.
        Assert.Equal("incomplete", State(day));
        Assert.Equal(0, day.GetProperty("missing").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, day.GetProperty("balance").ValueKind);

        api.FakeServices.LetGo(client.Name, slow);
        Assert.Equal("complete", State(await client.GetUpToDateAsync(Yesterday)));
    }

    [Theory]
    [InlineData(ConnectionService.Suunto, "watch", "eaten")]
    [InlineData(ConnectionService.Fitatu, "meals", "burned")]
    public async Task A_service_that_never_answers_is_named_and_can_be_asked_again(ConnectionService dead, string failed, string there)
    {
        await using var api = NewApi(limit: TimeSpan.FromMilliseconds(400));
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.Hold(client.Name, dead);

        var day = await client.GetUpToDateAsync(Yesterday);
        Assert.Equal([failed], Updates(day, "failed"));
        Assert.Equal(JsonValueKind.Object, day.GetProperty(there).ValueKind);
        Assert.Equal("incomplete", State(day));
        Assert.Equal(0, day.GetProperty("missing").GetArrayLength());

        // It is left alone for a while, however often the page is opened.
        var calls = api.FakeServices.CountCalls(dead, client.Name);
        await client.GetUpToDateAsync(Yesterday);
        Assert.Equal(calls, api.FakeServices.CountCalls(dead, client.Name));

        api.FakeServices.LetGo(client.Name, dead);
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(HttpMethod.Post, "/api/connections/retry")).StatusCode);
        day = await client.GetUpToDateAsync(Yesterday);
        Assert.Equal("complete", State(day));
        Assert.Empty(Updates(day, "failed"));
    }

    [Fact]
    public async Task What_is_stored_stays_when_a_service_fails()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        var before = await client.GetUpToDateAsync(Yesterday);
        _clock.SetTo("2036-05-13 15:00:00 +02:00");
        api.FakeServices.TakeDown(client.Name);

        var day = await client.GetUpToDateAsync(Yesterday);

        Assert.Equal(["meals", "watch"], Updates(day, "failed"));
        Assert.Equal("complete", State(day));
        Assert.Equal(before.GetProperty("balance").GetInt32(), day.GetProperty("balance").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/api/months/2036-05")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/api/year")).StatusCode);
    }

    [Fact]
    public async Task An_opened_day_does_not_wait_for_the_import_and_goes_before_it()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.Hold(client.Name, Suunto);
        await client.SendAsync(HttpMethod.Post, "/api/history-import");

        // The import itself waits for the watch now.
        var day = await UntilAsync(client, Yesterday, day => Updates(day, "checking").Count == 1);
        Assert.Equal(["watch"], Updates(day, "checking"));

        var opened = new DateOnly(2030, 1, 1);
        api.FakeServices.Hold(opened);
        await client.GetJsonAsync("/api/days/2030-01-01");
        api.FakeServices.LetGo(client.Name, Suunto);
        await Task.Delay(500);
        var asked = api.FakeServices.AskedDays.Count;
        await Task.Delay(500);
        Assert.Equal(asked, api.FakeServices.AskedDays.Count);

        api.FakeServices.LetGo(opened);
        await UntilAsync(() => api.FakeServices.AskedDays.Count > asked + 5);
    }

    [Fact]
    public async Task The_same_day_in_two_tabs_is_fetched_once()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.Hold(client.Name, Fitatu);
        api.FakeServices.Hold(client.Name, Suunto);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.GetJsonAsync(Yesterday)));
        LetGo(api, client);
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.GetUpToDateAsync(Yesterday)));

        Assert.Single(api.FakeServices.AskedDays);
        Assert.Equal(5, api.FakeServices.CountCalls(Suunto, client.Name)); // checking the token, and one export of four parts
    }

    [Fact]
    public async Task Leaving_a_day_neither_stops_its_fetch_nor_holds_up_the_next_one()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        var left = new DateOnly(2036, 5, 10);
        api.FakeServices.Hold(left);

        using (var leaving = new CancellationTokenSource())
        {
            await client.Http.GetAsync("/api/days/2036-05-10", leaving.Token);
            await leaving.CancelAsync();
        }

        var next = await client.GetUpToDateAsync(Yesterday);
        Assert.Equal(("2036-05-12", "complete"), (next.GetProperty("date").GetString(), State(next)));

        api.FakeServices.LetGo(left);
        await api.WaitForFetchesAsync();
        var back = await client.GetJsonAsync("/api/days/2036-05-10");
        Assert.Equal("2036-05-10", back.GetProperty("date").GetString());
        Assert.Equal(JsonValueKind.Object, back.GetProperty("eaten").ValueKind);
        Assert.Single(api.FakeServices.AskedDays, day => day.Date == left);
        Assert.Equal(5, api.FakeServices.CountCalls(Suunto, client.Name));
    }

    [Fact]
    public async Task After_a_restart_everything_is_there_at_once_and_only_newer_data_is_fetched_behind_it()
    {
        TestClient client, other;
        string yesterday, month, year;
        await using (var api = NewApi())
        {
            client = await api.SignInConnectedAccountAsync();
            other = await api.SignInConnectedAccountAsync();
            yesterday = WithoutUpdates(await client.GetUpToDateAsync(Yesterday));
            await client.GetUpToDateAsync(Today);
            month = WithoutUpdates(await client.GetJsonAsync("/api/months/2036-05"));
            year = WithoutUpdates(await client.GetJsonAsync("/api/year"));
        }

        Assert.Contains("\"state\":\"complete\"", yesterday);
        await using (var api = NewApi())
        {
            client = client.ReconnectTo(api);
            api.FakeServices.Hold(client.Name, Suunto);
            await client.Http.GetAsync("/api/account");
            await UntilAsync(() => api.FakeServices.CountCalls(Suunto, client.Name) == 4);
            Assert.Equal(0, api.FakeServices.CountCalls(Suunto, other.Name));

            var time = Stopwatch.StartNew();
            var day = await client.GetJsonAsync(Yesterday);
            Assert.Contains("watch", Updates(day, "checking"));
            Assert.Equal(yesterday, WithoutUpdates(day));
            Assert.Equal(month, WithoutUpdates(await client.GetJsonAsync("/api/months/2036-05")));
            Assert.Equal(year, WithoutUpdates(await client.GetJsonAsync("/api/year")));
            Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/api/checks/nights")).StatusCode);
            Assert.InRange(time.Elapsed.TotalSeconds, 0, 5);

            // The other account's watch data never shows up here.
            other = other.ReconnectTo(api);
            Assert.NotEqual(yesterday, WithoutUpdates(await other.GetJsonAsync(Yesterday)));

            api.FakeServices.LetGo(client.Name, Suunto);
            Assert.Equal("complete", State(await client.GetUpToDateAsync(Yesterday)));
            Assert.Equal(4, api.FakeServices.CountCalls(Suunto, client.Name));
        }
    }

    [Fact]
    public async Task Stored_watch_data_goes_with_the_connection_and_does_not_outlive_a_new_one()
    {
        TestClient client;
        await using (var api = NewApi())
        {
            client = await api.SignInConnectedAccountAsync();
            await client.GetUpToDateAsync(Yesterday);
            Assert.Equal(1, await CountStoredAsync(api, client));

            // Another person's watch could be behind the new connection.
            _clock.SetTo("2036-05-13 12:10:00 +02:00");
            await client.ConnectSuuntoAsync();
        }

        await using (var api = NewApi())
        {
            client = client.ReconnectTo(api);
            api.FakeServices.Hold(client.Name, Suunto);
            Assert.Equal(JsonValueKind.Null, (await client.GetJsonAsync(Yesterday)).GetProperty("burned").ValueKind);
            api.FakeServices.LetGo(client.Name, Suunto);
            Assert.Equal("complete", State(await client.GetUpToDateAsync(Yesterday)));

            await client.SendAsync(HttpMethod.Delete, "/api/connections/suunto");
            Assert.Equal(0, await CountStoredAsync(api, client));
            Assert.Equal(["watch"], (await client.GetUpToDateAsync(Yesterday)).GetProperty("missing").EnumerateArray().Select(side => side.GetString()));
        }

        static async Task<int> CountStoredAsync(BodyStackApi api, TestClient client)
        {
            using var scope = api.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var exports = await db.WatchExports.CountAsync(export => export.AccountId == client.AccountId);
            Assert.Equal(exports, await db.WatchMonths.CountAsync(month => month.AccountId == client.AccountId));
            return exports;
        }
    }

    [Fact]
    public async Task What_the_watch_sent_stays_when_its_connection_expires_and_later_days_miss_it()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        var before = await client.GetUpToDateAsync(Yesterday);
        api.FakeServices.Reject(client.Name);
        _clock.SetTo("2036-05-15 12:00:00 +02:00");

        await client.GetUpToDateAsync(Yesterday);
        var day = await client.GetUpToDateAsync(Yesterday);
        Assert.Equal(["watch"], Updates(day, "expired"));
        Assert.Equal(before.GetProperty("balance").GetInt32(), day.GetProperty("balance").GetInt32());

        var later = await client.GetUpToDateAsync("/api/days/2036-05-14");
        Assert.Equal(["watch"], later.GetProperty("missing").EnumerateArray().Select(side => side.GetString()));
    }

    [Fact]
    public async Task Old_days_are_asked_for_at_most_once_a_day_and_recent_ones_whenever_they_are_opened()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        const string old = "/api/days/2036-03-01";
        await client.GetUpToDateAsync(old);
        await client.GetUpToDateAsync(Yesterday);
        await client.GetUpToDateAsync(Yesterday);
        Assert.Equal(2, api.FakeServices.AskedDays.Count);

        _clock.SetTo("2036-05-13 15:00:00 +02:00");
        await client.GetUpToDateAsync(old);
        Assert.Equal(2, api.FakeServices.AskedDays.Count);
        await client.GetUpToDateAsync(Yesterday);
        Assert.Equal(3, api.FakeServices.AskedDays.Count);

        _clock.SetTo("2036-05-14 15:00:00 +02:00");
        await client.GetUpToDateAsync(old);
        Assert.Equal(4, api.FakeServices.AskedDays.Count);
    }

    [Fact]
    public async Task Meals_fetched_before_the_day_ended_do_not_make_it_complete()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        await client.GetUpToDateAsync(Today);
        _clock.SetTo("2036-05-14 08:00:00 +02:00");
        api.FakeServices.Hold(client.Name, Fitatu);

        foreach (var url in new[] { Today, $"{Today}?following=true" })
        {
            var day = await UntilAsync(client, url, day => !Updates(day, "checking").Contains("watch"));
            Assert.Equal(("incomplete", JsonValueKind.Null), (State(day), day.GetProperty("balance").ValueKind));
            Assert.Equal(JsonValueKind.Object, day.GetProperty("eaten").ValueKind);
        }

        api.FakeServices.LetGo(client.Name, Fitatu);
        Assert.Equal("complete", State(await client.GetUpToDateAsync(Today)));
    }

    private BodyStackApi NewApi(TimeSpan? limit = null) => new(_database, _keys.FullName, _clock)
    {
        FakeServices = new FakeServices { WatchDay = new(2036, 5, 12), HasSecondMorning = true },
        ConfigureServices = services =>
        {
            services.Configure<HistoryImportOptions>(options => options.PauseBetweenDays = TimeSpan.Zero);
            services.Configure<FetchOptions>(options =>
            {
                options.MealsLimit = limit ?? options.MealsLimit;
                options.WatchLimit = limit ?? options.WatchLimit;
            });
        },
    };

    private static void LetGo(BodyStackApi api, TestClient client)
    {
        api.FakeServices.LetGo(client.Name, Fitatu);
        api.FakeServices.LetGo(client.Name, Suunto);
    }

    private static string WithoutUpdates(JsonElement page)
        => string.Join(',', page.EnumerateObject().Where(property => property.Name != "updates").Select(property => $"\"{property.Name}\":{property.Value.GetRawText()}"));

    private static DateTimeOffset At(string local) => Domain.WatchDataBuilder.At(local);

    private static string? State(JsonElement day) => day.GetProperty("state").GetString();

    private static List<string?> Updates(JsonElement day, string kind)
        => day.GetProperty("updates").GetProperty(kind).EnumerateArray().Select(source => source.GetString()).ToList();

    private static async Task<JsonElement> UntilAsync(TestClient client, string url, Func<JsonElement, bool> condition)
    {
        JsonElement page = default;
        await UntilAsync(async () => condition(page = await client.GetJsonAsync(url)));
        return page;
    }

    private static Task UntilAsync(Func<bool> condition) => UntilAsync(() => Task.FromResult(condition()));

    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await condition())
        {
            await Task.Delay(20, timeout.Token);
        }
    }
}
