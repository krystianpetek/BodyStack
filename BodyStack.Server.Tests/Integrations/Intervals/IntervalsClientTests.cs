using System.Net;
using System.Text;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Intervals;
using BodyStack.Server.Integrations.Intervals;
using Xunit;

namespace BodyStack.Server.Tests.Integrations.Intervals;

/// <summary>Answers have the shape described in https://intervals.icu/api/v1/docs, with made-up values.</summary>
public sealed class IntervalsClientTests
{
    private static readonly DateOnly From = new(2026, 5, 1);
    private static readonly DateOnly To = new(2026, 5, 31);

    [Fact]
    public async Task Only_measured_weights_are_read()
    {
        const string answer = """
            [
              {"id":"2026-05-01","weight":74.25,"tempWeight":false},
              {"id":"2026-05-02","weight":74.25,"tempWeight":true},
              {"id":"2026-05-03","weight":73.899},
              {"id":"2026-05-04"},
              {"id":"2026-05-05","weight":null,"tempWeight":false},
              {"id":"2026-05-06","weight":0,"tempWeight":false},
              {"id":"not a date","weight":74},
              {"weight":74},
              "nonsense"
            ]
            """;

        var days = await Create(_ => StubHttpHandler.Json(answer)).GetWellnessAsync("made-up", From, To, default);

        Assert.Equal(
            new Dictionary<DateOnly, decimal> { [new(2026, 5, 1)] = 74.25m, [new(2026, 5, 3)] = 73.9m },
            days.Where(day => day.Kilograms is not null).ToDictionary(day => day.Day.Date, day => day.Kilograms!.Value));
    }

    [Fact]
    public async Task What_is_absent_zero_carried_over_or_nonsense_is_missing()
    {
        const string answer = """
            [
              {"id":"2026-05-01","kcalConsumed":2150,"protein":120.44,"carbohydrates":250,"fatTotal":70.5,"sleepSecs":25200,"hrv":61.5,"restingHR":47},
              {"id":"2026-05-02","kcalConsumed":0,"protein":0,"carbohydrates":0,"fatTotal":0,"sleepSecs":0,"hrv":0,"restingHR":0},
              {"id":"2026-05-03","kcalConsumed":null,"restingHR":47,"tempRestingHR":true},
              {"id":"2026-05-04","kcalConsumed":-5,"sleepSecs":9999999,"hrv":"high","restingHR":1e300}
            ]
            """;

        var days = await Create(_ => StubHttpHandler.Json(answer)).GetWellnessAsync("made-up", From, To, default);

        Assert.Equal(
            new IntervalsDay
            {
                Date = new(2026, 5, 1),
                Kilocalories = 2150,
                Protein = 120.4m,
                Carbohydrate = 250,
                Fat = 70.5m,
                SleepSeconds = 25200,
                Hrv = 61.5,
                RestingHeartRate = 47,
            },
            days[0].Day);
        Assert.All(days.Skip(1), day => Assert.True(day.Day.IsEmpty));
    }

    [Fact]
    public async Task Workouts_come_in_the_apps_own_words_and_never_with_a_route()
    {
        HttpRequestMessage? sent = null;
        const string answer = """
            [
              {"id":"i1","type":"TrailRun","start_date":"2026-05-02T05:30:00Z","moving_time":3600,"elapsed_time":4000,"distance":10000.5,"total_elevation_gain":250,"average_heartrate":148,"calories":720},
              {"id":"i2","type":"SomethingNew","start_date":"2026-05-03T05:30:00Z","elapsed_time":600,"calories":0},
              {"id":"from-strava"},
              {"id":"i3","type":"Run","start_date":"2026-05-03T05:30:00Z"}
            ]
            """;

        var workouts = await Create(request =>
        {
            sent = request;
            return StubHttpHandler.Json(answer);
        }).GetWorkoutsAsync("made-up", From, To, default);

        Assert.Equal(["trail_running", "other"], workouts.Select(w => w.Type));
        Assert.Equal((new DateTimeOffset(2026, 5, 2, 5, 30, 0, TimeSpan.Zero), 3600, 720, 10000.5), (workouts[0].StartedAt, workouts[0].DurationSeconds, workouts[0].Kilocalories, workouts[0].DistanceMeters));
        Assert.Equal((600, null, null), (workouts[1].DurationSeconds, workouts[1].Kilocalories, workouts[1].DistanceMeters));
        Assert.StartsWith("https://intervals.icu/api/v1/athlete/0/activities?oldest=2026-05-01&newest=2026-05-31&fields=", sent!.RequestUri!.ToString());
        Assert.DoesNotContain("latlng", sent.RequestUri.ToString());
        Assert.DoesNotContain("polyline", sent.RequestUri.ToString());
    }

    [Fact]
    public async Task Only_races_that_may_be_runs_are_read_from_the_calendar()
    {
        HttpRequestMessage? sent = null;
        var answer = $$"""
            [
              {"id":11,"category":"RACE_A","type":"Run","name":" Maraton\n","start_date_local":"2026-05-10T00:00:00","distance":42195,"moving_time":14400},
              {"id":12,"category":"RACE_B","start_date_local":"2026-05-11T00:00:00","distance_target":10000,"time_target":3000,"moving_time":3100},
              {"id":13,"category":"RACE_C","type":"TrailRun","name":"{{new string('x', 200)}}","start_date_local":"2026-05-12T09:00:00","distance":0,"moving_time":0},
              {"id":14,"category":"RACE_A","type":"Ride","name":"Rower","start_date_local":"2026-05-12T00:00:00"},
              {"id":15,"category":"WORKOUT","type":"Run","name":"Trening","start_date_local":"2026-05-12T00:00:00"},
              {"id":16,"category":"RACE_A","type":"Run","name":"Bez daty"}
            ]
            """;

        var races = await Create(request =>
        {
            sent = request;
            return StubHttpHandler.Json(answer);
        }).GetRacesAsync("made-up", From, To, default);

        Assert.Equal(["11", "12", "13"], races.Select(race => race.Id));
        Assert.Equal(("Maraton", new DateOnly(2026, 5, 10), 42195, 14400), (races[0].Name, races[0].Date, races[0].DistanceMeters, races[0].TargetSeconds));
        Assert.Equal(("", 10000, 3000), (races[1].Name, races[1].DistanceMeters, races[1].TargetSeconds));
        Assert.Equal((80, null, null), (races[2].Name.Length, races[2].DistanceMeters, races[2].TargetSeconds));
        Assert.StartsWith(
            "https://intervals.icu/api/v1/athlete/0/events?oldest=2026-05-01&newest=2026-05-31&category=RACE_A,RACE_B,RACE_C&fields=",
            sent!.RequestUri!.ToString());
    }

    [Fact]
    public async Task It_asks_once_for_the_day_with_the_key_as_a_password()
    {
        HttpRequestMessage? sent = null;
        await Create(request =>
        {
            sent = request;
            return StubHttpHandler.Json("[]");
        }).GetWellnessAsync("made-up", From, To, default);

        Assert.Equal(HttpMethod.Get, sent!.Method);
        Assert.Equal(
            "https://intervals.icu/api/v1/athlete/0/wellness?oldest=2026-05-01&newest=2026-05-31&fields=id,weight,tempWeight,kcalConsumed,protein,fatTotal,carbohydrates,sleepSecs,hrv,restingHR,tempRestingHR",
            sent.RequestUri!.ToString());
        Assert.Equal("Basic", sent.Headers.Authorization!.Scheme);
        Assert.Equal("API_KEY:made-up", Encoding.ASCII.GetString(Convert.FromBase64String(sent.Headers.Authorization.Parameter!)));
        Assert.DoesNotContain("made-up", sent.RequestUri.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task A_refused_key_is_told_apart_from_a_service_that_is_down(HttpStatusCode refused)
    {
        await Assert.ThrowsAsync<ServiceUnauthorizedException>(() => AskAsync(_ => new(refused)));

        var guarded = new HttpResponseMessage(HttpStatusCode.Forbidden) { Headers = { { "cf-mitigated", "challenge" } } };
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => AskAsync(_ => guarded));
    }

    [Theory]
    [InlineData("370", 370)]
    [InlineData(null, 900)]
    public async Task It_waits_as_long_as_it_is_asked_to(string? retryAfter, int seconds)
    {
        var busy = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        if (retryAfter is not null)
        {
            busy.Headers.Add("Retry-After", retryAfter);
        }

        var limit = await Assert.ThrowsAsync<LimitReachedException>(() => AskAsync(_ => busy));

        Assert.Equal(("service_busy", seconds), (limit.ErrorCode, (int)limit.RetryAfter.TotalSeconds));
    }

    [Fact]
    public async Task A_broken_a_redirected_and_a_huge_answer_are_all_a_service_that_is_down()
    {
        Func<HttpResponseMessage>[] answers =
        [
            () => StubHttpHandler.Json("<html>"),
            () => StubHttpHandler.Json("""{"error":"no"}"""),
            () => new(HttpStatusCode.Redirect) { Headers = { Location = new("https://example.com") } },
            () => new(HttpStatusCode.InternalServerError),
            () => StubHttpHandler.Json($"[{new string(' ', 8 * 1024 * 1024)}]"),
            () => throw new TaskCanceledException("too slow"),
        ];

        foreach (var answer in answers)
        {
            await Assert.ThrowsAsync<ServiceUnavailableException>(() => AskAsync(_ => answer()));
        }
    }

    [Fact]
    public void The_key_never_follows_a_redirect()
        => Assert.False(Assert.IsType<SocketsHttpHandler>(IntervalsClient.CreateHandler()).AllowAutoRedirect);

    private static Task AskAsync(Func<HttpRequestMessage, HttpResponseMessage> answer)
        => Create(answer).GetWellnessAsync("made-up", From, To, default);

    private static IntervalsClient Create(Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        var http = new HttpClient(new StubHttpHandler(answer));
        IntervalsClient.Configure(http);
        return new IntervalsClient(http, TimeProvider.System);
    }
}
