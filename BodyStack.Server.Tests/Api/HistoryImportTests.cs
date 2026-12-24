using System.Net;
using System.Text.Json;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Imports;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>The made-up watch recorded one day, 12 May 2036. "Today" is a few weeks later. In the past, the cookies would have expired.</summary>
[Collection(ApiCollection.Name)]
public sealed class HistoryImportTests(ApiFixture fixture) : IDisposable
{
    private const string Url = "/api/history-import";

    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");
    private readonly string _database = fixture.NewDatabase();

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task Everything_since_the_first_day_of_either_service_is_fetched_once()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.FirstMeals[client.Name] = new(2036, 3, 10);
        Assert.Equal("none", (await ReadAsync(client)).Status);
        await using var updates = await client.ListenAsync();

        Assert.Equal(HttpStatusCode.Accepted, (await client.SendAsync(HttpMethod.Post, Url)).StatusCode);
        var finished = await WaitForAsync(client, "finished");

        Assert.Equal(new DateOnly(2036, 5, 12), finished.FirstWatchDate);
        Assert.Equal(new DateOnly(2036, 3, 10), finished.FirstMealDate);
        Assert.Null(finished.Error);

        // Back to the first meal, and one more year to be sure that there is nothing older.
        var asked = api.FakeServices.AskedDays.Select(day => day.Date).ToList();
        Assert.Equal(asked.OrderDescending().Distinct(), asked);
        Assert.Equal(new DateOnly(2036, 6, 10), asked[0]);
        Assert.Equal(new DateOnly(2036, 3, 10).AddDays(-365), asked[^1]);

        var march = await client.GetJsonAsync("/api/months/2036-03");
        Assert.Equal(22, march.GetProperty("days").EnumerateArray().Count(day => day.GetProperty("eaten").ValueKind == JsonValueKind.Number));

        Assert.Equal("finished", updates.History[^1].Status);
        var may = updates.History.Where(p => p.Month == "2036-05").ToList();
        Assert.All(may, p => Assert.Equal(31, p.DaysTotal));
        Assert.Equal(may.Select(p => p.DaysDone).Order(), may.Select(p => p.DaysDone));
        Assert.Contains(may, p => p is { MonthsDone: 1, MonthsTotal: 2 });
        Assert.Contains(updates.History, p => p is { Month: "2035-12", MonthsTotal: null });
    }

    [Fact]
    public async Task A_second_import_asks_only_for_what_can_have_changed()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.FirstMeals[client.Name] = new(2036, 6, 1);
        await client.SendAsync(HttpMethod.Post, Url);
        await WaitForAsync(client, "finished");
        api.FakeServices.AskedDays.Clear();

        await client.SendAsync(HttpMethod.Post, Url);
        await WaitForAsync(client, "finished");

        Assert.Equal([new DateOnly(2036, 6, 10)], api.FakeServices.AskedDays.Select(day => day.Date));
    }

    [Fact]
    public async Task It_stops_when_told_to_and_goes_on_from_there_even_after_a_restart()
    {
        TestClient client;
        List<DateOnly> before;
        await using (var api = NewApi(pause: 20))
        {
            client = await api.SignInConnectedAccountAsync();
            await client.SendAsync(HttpMethod.Post, Url);
            await UntilAsync(() => api.FakeServices.AskedDays.Count >= 5);

            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(HttpMethod.Post, $"{Url}/stop")).StatusCode);
            Assert.Equal("stopped", (await ReadAsync(client)).Status);
            await Task.Delay(200);
            before = api.FakeServices.AskedDays.Select(day => day.Date).ToList();
            await Task.Delay(300);
            Assert.Equal(before.Count, api.FakeServices.AskedDays.Count);
        }

        await using (var api = NewApi(pause: 20))
        {
            client = client.ReconnectTo(api);
            await Task.Delay(200);
            Assert.Equal("stopped", (await ReadAsync(client)).Status);
            Assert.Empty(api.FakeServices.AskedDays);

            await client.SendAsync(HttpMethod.Post, Url);
            await UntilAsync(() => api.FakeServices.AskedDays.Count >= 5);

            // The day it was busy with when it was stopped may be asked for again.
            Assert.InRange(api.FakeServices.AskedDays.First().Date, before[^1].AddDays(-1), before[^1]);
        }
    }

    [Fact]
    public async Task A_running_import_goes_on_by_itself_after_a_restart()
    {
        TestClient client;
        FakeServices before;
        await using (var api = NewApi(pause: 20))
        {
            before = api.FakeServices;
            client = await api.SignInConnectedAccountAsync();
            await client.SendAsync(HttpMethod.Post, Url);
            await UntilAsync(() => before.AskedDays.Count >= 5);
        }

        await using (var api = NewApi(pause: 20))
        {
            client = client.ReconnectTo(api);
            await UntilAsync(() => api.FakeServices.AskedDays.Count >= 3);

            // The day it was busy with may be asked for again.
            var reached = before.AskedDays.Last().Date;
            Assert.InRange(api.FakeServices.AskedDays.First().Date, reached.AddDays(-1), reached);
            Assert.Equal("running", (await ReadAsync(client)).Status);
        }
    }

    [Fact]
    public async Task Recalculating_a_month_does_not_wait_for_it()
    {
        await using var api = NewApi(pause: 60_000);
        var client = await api.SignInConnectedAccountAsync();
        await client.SendAsync(HttpMethod.Post, Url);
        await UntilAsync(() => !api.FakeServices.AskedDays.IsEmpty);

        await client.RecalculateAsync("2036-05");

        Assert.Equal("running", (await ReadAsync(client)).Status);
    }

    [Fact]
    public async Task It_gives_up_after_several_failures_and_can_be_started_again()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.FirstMeals[client.Name] = new(2036, 6, 1);
        api.FakeServices.TakeDown(client.Name);

        await client.SendAsync(HttpMethod.Post, Url);
        var failed = await WaitForAsync(client, "failed");
        Assert.Equal("service_unavailable", failed.Error);
        Assert.InRange(api.FakeServices.UsedTokens.Count(used => used.AccountId == client.AccountId), 5, 40);

        api.FakeServices.BringBack(client.Name);
        await client.SendAsync(HttpMethod.Post, Url);
        Assert.Null((await WaitForAsync(client, "finished")).Error);
    }

    [Fact]
    public async Task An_expired_connection_is_reported_and_the_import_waits_for_a_new_one()
    {
        await using var api = NewApi();
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.FirstMeals[client.Name] = new(2036, 6, 1);
        api.FakeServices.Reject($"{client.Name}|first");
        api.FakeServices.Reject($"{client.Name}|refresh");

        await client.SendAsync(HttpMethod.Post, Url);
        Assert.Equal("connection_expired", (await WaitForAsync(client, "failed")).Error);

        var again = await client.SendAsync(HttpMethod.Post, Url);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains("connection_expired", await again.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task One_service_is_enough_and_none_is_not()
    {
        await using var api = NewApi();
        var neither = await api.SignInNewAccountAsync();
        var refused = await neither.SendAsync(HttpMethod.Post, Url);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("connection_missing", await refused.Content.ReadAsStringAsync());

        var onlyWatch = await api.SignInNewAccountAsync();
        await onlyWatch.ConnectSuuntoAsync();
        await onlyWatch.SendAsync(HttpMethod.Post, Url);
        var watch = await WaitForAsync(onlyWatch, "finished");
        Assert.Equal(new DateOnly(2036, 5, 12), watch.FirstWatchDate);
        Assert.Null(watch.FirstMealDate);
        Assert.Empty(api.FakeServices.AskedDays);

        var onlyMeals = await api.SignInNewAccountAsync();
        api.FakeServices.FirstMeals[onlyMeals.Name] = new(2036, 6, 1);
        await onlyMeals.ConnectFitatuAsync();
        await onlyMeals.SendAsync(HttpMethod.Post, Url);
        var meals = await WaitForAsync(onlyMeals, "finished");
        Assert.Equal(new DateOnly(2036, 6, 1), meals.FirstMealDate);
        Assert.Null(meals.FirstWatchDate);
    }

    [Fact]
    public async Task Disconnecting_fitatu_ends_the_import()
    {
        await using var api = NewApi(pause: 20);
        var client = await api.SignInConnectedAccountAsync();
        await client.SendAsync(HttpMethod.Post, Url);
        await UntilAsync(() => api.FakeServices.AskedDays.Count >= 3);

        await client.SendAsync(HttpMethod.Delete, "/api/connections/fitatu");
        await Task.Delay(200);

        Assert.Equal("none", (await ReadAsync(client)).Status);
        Assert.Empty(await ReadStoredAsync(api, client));
    }

    [Fact]
    public async Task An_import_belongs_to_one_account()
    {
        await using var api = NewApi(pause: 20);
        var alice = await api.SignInConnectedAccountAsync();
        var bob = await api.SignInConnectedAccountAsync();
        await using var aliceUpdates = await alice.ListenAsync();
        await using var bobUpdates = await bob.ListenAsync();

        await alice.SendAsync(HttpMethod.Post, Url);
        await UntilAsync(() => aliceUpdates.History.Count >= 5);
        await bob.SendAsync(HttpMethod.Post, $"{Url}/stop");
        var count = aliceUpdates.History.Count;
        await UntilAsync(() => aliceUpdates.History.Count >= count + 3);

        Assert.Equal("none", (await ReadAsync(bob)).Status);
        Assert.Equal("running", (await ReadAsync(alice)).Status);
        Assert.Empty(bobUpdates.History);
        Assert.DoesNotContain(api.FakeServices.AskedDays, day => day.Name == bob.Name);
        Assert.Empty(await ReadStoredAsync(api, bob));
    }

    [Fact]
    public async Task Two_accounts_take_turns()
    {
        await using var api = NewApi(pause: 10);
        var alice = await api.SignInConnectedAccountAsync();
        var bob = await api.SignInConnectedAccountAsync();

        await alice.SendAsync(HttpMethod.Post, Url);
        await bob.SendAsync(HttpMethod.Post, Url);
        await UntilAsync(() => api.FakeServices.AskedDays.Count >= 30);

        var names = api.FakeServices.AskedDays.Skip(10).Take(20).Select(day => day.Name).ToList();
        Assert.Equal(10, names.Count(name => name == alice.Name));
    }

    [Fact]
    public async Task A_failing_import_does_not_hold_up_the_others()
    {
        // One failure would keep a worker with a pause of its own busy for longer than the test waits.
        await using var api = NewApi(pauseAfterFailure: TimeSpan.FromMinutes(10));
        var alice = await api.SignInConnectedAccountAsync();
        var bob = await api.SignInConnectedAccountAsync();
        api.FakeServices.TakeDown(alice.Name);
        api.FakeServices.FirstMeals[bob.Name] = new(2036, 6, 1);

        await alice.SendAsync(HttpMethod.Post, Url);
        await UntilAsync(() => api.FakeServices.UsedTokens.Any(used => used.AccountId == alice.AccountId && used.Token.Contains(alice.Name)));
        await Task.Delay(300);
        await bob.SendAsync(HttpMethod.Post, Url);

        Assert.Null((await WaitForAsync(bob, "finished")).Error);
        Assert.Equal("running", (await ReadAsync(alice)).Status);
    }

    [Fact]
    public async Task An_import_whose_meals_the_database_refuses_gives_up_and_lets_the_others_go_on()
    {
        await using var api = NewApi(pauseAfterFailure: TimeSpan.FromMilliseconds(100));
        var alice = await api.SignInConnectedAccountAsync();
        var bob = await api.SignInConnectedAccountAsync();
        api.FakeServices.Products[alice.Name] = "Por\0ridge"; // the real client leaves this character out
        api.FakeServices.FirstMeals[bob.Name] = new(2036, 6, 1);

        await alice.SendAsync(HttpMethod.Post, Url);
        await bob.SendAsync(HttpMethod.Post, Url);

        Assert.Null((await WaitForAsync(bob, "finished")).Error);
        Assert.Equal("unexpected", (await WaitForAsync(alice, "failed")).Error);
        Assert.Equal(5, api.FakeServices.AskedDays.Count(day => day.Name == alice.Name));

        // Started again, it gets all its attempts again.
        api.FakeServices.Products.Clear();
        api.FakeServices.FirstMeals[alice.Name] = new(2036, 6, 1);
        await alice.SendAsync(HttpMethod.Post, Url);
        Assert.Null((await WaitForAsync(alice, "finished")).Error);
    }

    [Fact]
    public async Task Nights_and_workouts_are_stored_until_suunto_is_disconnected()
    {
        await using var api = NewApi();
        var alice = await api.SignInConnectedAccountAsync();
        var bob = await api.SignInConnectedAccountAsync();

        foreach (var client in new[] { alice, bob })
        {
            var (sleep, workouts) = await ReadWatchHistoryAsync(client);
            Assert.Equal(new DateOnly(2036, 5, 12), Assert.Single(sleep).Date);
            Assert.Equal(20000 + FakeServices.EnergyOf(client.Name), sleep[0].DurationSeconds);
            Assert.Null(sleep[0].AverageHrv);
            Assert.Null(sleep[0].DeepSeconds);
            var workout = Assert.Single(workouts);
            Assert.Equal($"workout-of-{client.Name}", workout.Id);
            Assert.Equal(new DateTime(2036, 5, 12, 10, 0, 0), workout.LocalStart);
            Assert.Equal(new DateTime(2036, 5, 12, 11, 0, 0), workout.LocalEnd);
        }

        // When Suunto does not answer, what is stored is still there.
        api.FakeServices.Reject(alice.Name);
        await alice.ConnectFitatuAsync();
        Assert.Single((await ReadWatchHistoryAsync(alice)).Workouts);

        await alice.SendAsync(HttpMethod.Delete, "/api/connections/suunto");
        Assert.Empty((await ReadWatchHistoryAsync(alice)).Sleep);
        Assert.Empty((await ReadWatchHistoryAsync(alice)).Workouts);
        Assert.Single((await ReadWatchHistoryAsync(bob)).Workouts);

        async Task<(IReadOnlyList<SleepRecord> Sleep, IReadOnlyList<WorkoutRecord> Workouts)>
            ReadWatchHistoryAsync(TestClient client)
        {
            using var scope = api.Services.CreateScope();
            var account = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(a => a.Id == client.AccountId);
            await scope.ServiceProvider.GetRequiredService<SuuntoWatch>().TryGetDataAsync(account, default);
            var history = scope.ServiceProvider.GetRequiredService<WatchHistory>();
            var (from, to) = (new DateOnly(2036, 1, 1), new DateOnly(2036, 12, 31));
            return (await history.GetSleepAsync(account, from, to, default), await history.GetWorkoutsAsync(account, from, to, default));
        }
    }

    private BodyStackApi NewApi(int pause = 0, TimeSpan? pauseAfterFailure = null) => new(_database, _keys.FullName, new TestClock("2036-06-10 12:00:00 +02:00"))
    {
        FakeServices = new FakeServices { WatchDay = new(2036, 5, 12) },
        ConfigureServices = services => services.Configure<HistoryImportOptions>(options =>
        {
            options.PauseBetweenDays = TimeSpan.FromMilliseconds(pause);
            options.PauseAfterFailure = pauseAfterFailure ?? TimeSpan.FromMilliseconds(5);
        }),
    };

    private static async Task<HistoryImportView> ReadAsync(TestClient client)
        => (await client.GetJsonAsync(Url)).Deserialize<HistoryImportView>(JsonSerializerOptions.Web)!;

    private static async Task<HistoryImportView> WaitForAsync(TestClient client, string status)
    {
        HistoryImportView view = null!;
        await UntilAsync(async () => (view = await ReadAsync(client)).Status == status);
        return view;
    }

    private static Task UntilAsync(Func<bool> condition) => UntilAsync(() => Task.FromResult(condition()));

    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await condition())
        {
            await Task.Delay(100, timeout.Token);
        }
    }

    private static async Task<List<DateOnly>> ReadStoredAsync(BodyStackApi api, TestClient client)
    {
        using var scope = api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EatenDays
            .Where(day => day.AccountId == client.AccountId)
            .Select(day => day.Date)
            .ToListAsync();
    }
}
