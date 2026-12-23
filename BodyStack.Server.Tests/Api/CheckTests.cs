using System.Diagnostics;
using System.Net;
using BodyStack.Server.Domain.Checks;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class CheckTests(ApiFixture fixture, ITestOutputHelper output) : IDisposable
{
    private readonly BodyStackApi _api = fixture.Api;
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task Each_account_gets_answers_from_its_own_data_only()
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, new TestClock("2036-05-20 12:00:00 +02:00"))
        {
            FakeServices = new FakeServices { WatchDay = new(2036, 5, 12), HasSecondNight = true },
        };
        var alice = await api.SignInConnectedAccountAsync("alice");
        var bob = await api.SignInConnectedAccountAsync("bob");
        await alice.SendAsync(HttpMethod.Put, "/api/weights/2036-05-12", new { kg = 61.5 });
        await bob.SendAsync(HttpMethod.Put, "/api/weights/2036-05-12", new { kg = 82.5 });

        foreach (var url in new[] { "/api/checks/nights?cause=nap&effect=sleepLength", "/api/checks/watch" })
        {
            var first = (Alice: await alice.Http.GetStringAsync(url), Bob: await bob.Http.GetStringAsync(url));
            var second = (Alice: await alice.Http.GetStringAsync(url), Bob: await bob.Http.GetStringAsync(url));

            Assert.Equal(first, second);
            Assert.NotEqual(first.Alice, first.Bob);
        }

        Assert.Equal([(20000 + FakeServices.EnergyOf("alice")) / 60.0], await ValuesAsync(alice), (a, b) => Math.Abs(a - b) < 0.01);
        Assert.Contains("61.5", await alice.Http.GetStringAsync("/api/checks/watch"));
        Assert.DoesNotContain("82.5", await alice.Http.GetStringAsync("/api/checks/watch"));

        static async Task<IEnumerable<double>> ValuesAsync(TestClient client)
            => (await client.GetJsonAsync("/api/checks/nights?cause=nap&effect=sleepLength")).GetProperty("nights").EnumerateArray()
                .Select(night => night.GetProperty("value").GetDouble()).ToList();
    }

    [Theory]
    [InlineData("/api/checks/nights?cause=moon")]
    [InlineData("/api/checks/nights?cause=99")]
    [InlineData("/api/checks/nights?effect=99")]
    [InlineData("/api/checks/watch?weeks=5")]
    [InlineData("/api/checks/watch?weeks=x")]
    public async Task There_are_no_other_questions(string url)
        => Assert.Equal(HttpStatusCode.BadRequest, (await (await _api.SignInConnectedAccountAsync()).Http.GetAsync(url)).StatusCode);

    [Fact]
    public async Task A_missing_connection_is_named_only_when_the_question_needs_it()
    {
        var client = await _api.SignInNewAccountAsync();
        await AssertMissingAsync("/api/checks/nights", "suunto");
        await AssertMissingAsync("/api/checks/watch", "suunto");

        await client.ConnectSuuntoAsync();
        await AssertMissingAsync("/api/checks/nights?cause=deficit", "fitatu");
        await AssertMissingAsync("/api/checks/watch", "fitatu");
        Assert.Equal("tooFewNights", (await client.GetJsonAsync("/api/checks/nights?cause=nap")).GetProperty("answer").GetString());

        async Task AssertMissingAsync(string url, string service)
        {
            var response = await client.Http.GetAsync(url);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains("connection_missing", body);
            Assert.Contains(service, body);
        }
    }

    /// <summary>
    /// The answers of the demo are the same for everybody, so they are kept in memory. The database proves it: with the
    /// meals and weights gone, the answers are still there. They follow the story once it has moved on.
    /// </summary>
    [Fact]
    public async Task Visitors_of_the_demo_get_answers_that_are_ready_until_the_story_changes()
    {
        var clock = new TestClock("2026-12-22 14:01:00 +01:00");
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, clock);
        var urls = new[] { "/api/checks/nights", "/api/checks/nights?effect=deepSleep", "/api/checks/watch", "/api/checks/watch?weeks=16", "/api/races/plan" };
        var first = await ReadAllAsync(await api.OpenDemoAsync());
        await EmptyAsync();

        Assert.Equal(first, await ReadAllAsync(await api.OpenDemoAsync()));
        Assert.NotEqual(first[4], await (await api.OpenDemoAsync()).Http.GetStringAsync("/api/races/plan?seconds=9000"));

        // The next ten minutes of the watch.
        clock.SetTo("2026-12-22 14:10:05 +01:00");
        await EmptyAsync();
        Assert.All(first.Zip(await ReadAllAsync(await api.OpenDemoAsync())).Take(4), pair => Assert.NotEqual(pair.First, pair.Second));

        async Task<string[]> ReadAllAsync(TestClient visitor) => await Task.WhenAll(urls.Select(visitor.Http.GetStringAsync));

        async Task EmptyAsync()
        {
            using var scope = api.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.EatenDays.ExecuteDeleteAsync();
            await db.Weights.ExecuteDeleteAsync();
            await db.Workouts.ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task Many_visitors_at_once_are_not_told_that_the_demo_is_busy()
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName);
        var visitors = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => api.OpenDemoAsync()));

        var answers = await Task.WhenAll(visitors.SelectMany(visitor => Enum.GetValues<CheckCause>()
            .Select(cause => $"/api/checks/nights?cause={cause}")
            .Concat(["/api/checks/watch", "/api/races/plan", "/api/races/plan?seconds=9000", "/api/races/plan?gels=3"])
            .Select(url => visitor.Http.GetAsync(url))));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
    }

    [Theory]
    [InlineData("2026-12-22 14:00:00 +01:00")]
    [InlineData("2027-03-01 07:30:00 +01:00")]
    [InlineData("2027-05-31 22:00:00 +02:00")]
    [InlineData("2027-08-15 12:00:00 +02:00")]
    [InlineData("2027-10-31 22:00:00 +01:00")]
    [InlineData("2028-02-29 22:00:00 +01:00")]
    public async Task The_demo_has_a_yes_a_no_and_too_few_nights_and_a_watch_that_shows_too_much(string now)
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, new TestClock(now));
        var visitor = await api.OpenDemoAsync();

        foreach (var cause in Enum.GetValues<CheckCause>())
        {
            foreach (var effect in Enum.GetValues<CheckEffect>())
            {
                var time = Stopwatch.StartNew();
                var check = await visitor.GetJsonAsync($"/api/checks/nights?cause={cause}&effect={effect}");
                output.WriteLine($"{cause} {effect}: {check.GetProperty("answer")} {check.GetProperty("difference")} ± {check.GetProperty("margin")} "
                    + $"({check.GetProperty("after").GetProperty("nights")} and {check.GetProperty("others").GetProperty("nights")}) "
                    + $"{check.GetProperty("hardWorkout")} {check.GetProperty("leftOut")} in {time.ElapsedMilliseconds} ms");

                var expected = (cause, effect) switch
                {
                    (CheckCause.Nap, _) => "tooFewNights",
                    (CheckCause.LateWorkout, _) => "noDifference",
                    (CheckCause.Deficit, CheckEffect.Hrv) => "difference",
                    (CheckCause.LongRun, CheckEffect.SleepLength) => "difference",
                    _ => null,
                };
                Assert.Equal(expected ?? check.GetProperty("answer").GetString(), check.GetProperty("answer").GetString());
            }
        }

        foreach (var weeks in WatchCheck.Periods)
        {
            var time = Stopwatch.StartNew();
            var watch = await visitor.GetJsonAsync($"/api/checks/watch?weeks={weeks}");
            output.WriteLine($"{weeks} weeks: {watch.GetProperty("answer")} {watch.GetProperty("excess")} ± {watch.GetProperty("excessMargin")} "
                + $"{watch.GetProperty("watchKcal")} {watch.GetProperty("bodyKcal")} ± {watch.GetProperty("bodyMargin")} in {time.ElapsedMilliseconds} ms");

            Assert.Equal(weeks < WatchCheck.ReliableWeeks ? "tooUncertain" : "difference", watch.GetProperty("answer").GetString());
            Assert.Equal("connected", watch.GetProperty("intervals").GetProperty("status").GetString());
        }
    }
}
