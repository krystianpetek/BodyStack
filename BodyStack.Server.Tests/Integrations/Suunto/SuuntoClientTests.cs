using System.IO.Compression;
using System.Net;
using System.Text;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Integrations.Suunto;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BodyStack.Server.Tests.Integrations.Suunto;

public sealed class SuuntoClientTests
{
    private const string ActivityLines = """
        {"timestamp":"2025-05-12T08:10:00.000+02:00","entryData":{"hr":1.5,"stepCount":90,"energyConsumption":8368.0}}
        {"timestamp":"2025-05-12T08:00:00.000+02:00","entryData":{"hr":1.1,"stepCount":10,"energyConsumption":4184.0}}
        not json
        {"timestamp":"2025-05-12T06:00:00.000+00:00","entryData":{"hr":1.1,"stepCount":10,"energyConsumption":4184.0}}
        """;

    [Fact]
    public async Task Activity_is_read_in_kcal_and_repeated_or_broken_lines_are_skipped()
    {
        var samples = await CreateClient(StubHttpHandler.Json(ActivityLines)).GetActivityAsync("token", default);

        Assert.Equal([1, 2], samples.Select(s => s.Kilocalories));
        Assert.Equal([10, 90], samples.Select(s => s.Steps));
        Assert.Equal(new DateTimeOffset(2025, 5, 12, 6, 0, 0, TimeSpan.Zero), samples[0].Start);
    }

    [Fact]
    public async Task An_export_can_arrive_gzipped_without_saying_so()
    {
        var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionMode.Compress))
        {
            gzip.Write(Encoding.UTF8.GetBytes(ActivityLines));
        }

        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(compressed.ToArray()) };

        Assert.Equal(2, (await CreateClient(response).GetActivityAsync("token", default)).Count);
    }

    [Fact]
    public async Task The_longest_snapshot_of_a_sleep_wins()
    {
        const string lines = """
            {"timestamp":"2025-05-11T23:00:00.000+02:00","entryData":{"sleepId":1,"duration":3600.0,"isNap":false}}
            {"timestamp":"2025-05-11T23:00:00.000+02:00","entryData":{"sleepId":1,"duration":25200.0,"isNap":false}}
            {"timestamp":"2025-05-12T14:00:00.000+02:00","entryData":{"sleepId":2,"duration":1200.0,"isNap":true}}
            """;

        var sleep = await CreateClient(StubHttpHandler.Json(lines)).GetSleepAsync("token", default);

        Assert.Equal([TimeSpan.FromHours(7), TimeSpan.FromMinutes(20)], sleep.Select(s => s.Duration));
        Assert.Equal([false, true], sleep.Select(s => s.IsNap));
    }

    [Fact]
    public async Task What_a_night_was_like_is_read_and_whatever_is_missing_stays_missing()
    {
        const string lines = """
            {"timestamp":"2025-05-10T23:00:00.000+02:00","entryData":{"sleepId":1,"duration":25200.0,"isNap":false,"avgHrv":58.4,"hrMin":0.75,"hrAvg":0.9,"deepSleepDuration":5400.0,"lightSleepDuration":12600.0,"remSleepDuration":5400.0,"wakeAfterSleepOnsetDuration":1800.0,"sleepOnsetLatencyDuration":600.0}}
            {"timestamp":"2025-05-11T23:00:00.000+02:00","entryData":{"sleepId":2,"duration":25200.0,"isNap":false}}
            """;

        var sleep = await CreateClient(StubHttpHandler.Json(lines)).GetSleepAsync("token", default);

        Assert.Equal(58.4, sleep[0].AverageHrv);
        Assert.Equal(45, sleep[0].LowestHeartRate!.Value, 6); // 0.75 beats a second
        Assert.Equal(54, sleep[0].AverageHeartRate!.Value, 6);
        Assert.Equal(TimeSpan.FromMinutes(90), sleep[0].Deep);
        Assert.Equal(TimeSpan.FromMinutes(210), sleep[0].Light);
        Assert.Equal(TimeSpan.FromMinutes(90), sleep[0].Rem);
        Assert.Equal(TimeSpan.FromMinutes(30), sleep[0].Awake);
        Assert.Equal(TimeSpan.FromMinutes(10), sleep[0].FallingAsleep);
        Assert.Equal(new SleepSession(sleep[1].Start, TimeSpan.FromHours(7), IsNap: false), sleep[1]);
    }

    [Fact]
    public async Task Stress_score_temperature_and_time_offset_of_a_workout_are_read_when_they_are_there()
    {
        const string json = """
            {"payload":[
              {"workoutKey":"a","activityId":1,"startTime":1747029600000,"totalTime":1800.0,"timeOffsetInMinutes":120,
               "tss":{"trainingStressScore":48.2},"extensions":[{"type":"FitnessExtension"},{"type":"SummaryExtension","avgTemperature":291.15}]},
              {"workoutKey":"b","activityId":1,"startTime":1747040400000,"totalTime":60.0,"tss":null,"extensions":[]}
            ]}
            """;

        var workouts = await CreateClient(StubHttpHandler.Json(json)).GetWorkoutsAsync("token", default);

        Assert.Equal(48.2, workouts[0].TrainingStressScore);
        Assert.Equal(18, workouts[0].AverageTemperature!.Value, 6); // from kelvins
        Assert.Equal(TimeSpan.FromHours(2), workouts[0].UtcOffset);
        Assert.Null(workouts[1].TrainingStressScore);
        Assert.Null(workouts[1].AverageTemperature);
        Assert.Null(workouts[1].UtcOffset);
    }

    [Fact]
    public async Task Workouts_are_read_and_unreadable_ones_skipped()
    {
        const string json = """
            {"payload":[
              {"workoutKey":"\u0000a","activityId":1,"startTime":1747029600000,"totalTime":1800.0,"totalDistance":5000.0,"totalAscent":0.0,
               "totalDescent":12.0,"energyConsumption":400,"hrdata":{"workoutAvgHR":150,"workoutMaxHR":180},
               "extensions":[{"type":"SummaryExtension","feeling":4},
                             {"type":"IntensityExtension","zones":{"heartRate":{"zone1":{"totalTime":600.0,"lowerLimit":1.5}}}}]},
              {"workoutKey":"b","activityId":9999,"startTime":1747040400000,"totalTime":60.0,"energyConsumption":0},
              {"activityId":1}
            ]}
            """;

        var workouts = await CreateClient(StubHttpHandler.Json(json)).GetWorkoutsAsync("token", default);

        Assert.Equal(["a", "b"], workouts.Select(w => w.Id)); // without what the database cannot store
        Assert.Equal(["running", "other"], workouts.Select(w => w.Type));
        Assert.Equal([400, null], workouts.Select(w => w.Kilocalories));
        Assert.Equal(150, workouts[0].AverageHeartRate);
        Assert.Null(workouts[0].AscentMeters);
        Assert.Equal([new HeartRateZone(1, 1.5, 600)], workouts[0].HeartRateZones);
    }

    [Fact]
    public async Task The_profile_is_converted_to_kilograms_and_a_birth_date()
    {
        const string json = """{"payload":{"weight":80500,"height":181,"gender":"FEMALE","birthdate":631152000000}}""";

        var profile = await CreateClient(StubHttpHandler.Json(json)).GetProfileAsync("token", default);

        Assert.Equal(new BodyProfile(80.5, 181, new DateOnly(1990, 1, 1), "FEMALE"), profile);
        Assert.Equal(34, profile.GetAge(new DateOnly(2024, 12, 31)));
        Assert.Equal(35, profile.GetAge(new DateOnly(2025, 1, 1)));
    }

    [Fact]
    public async Task A_rejected_token_is_told_apart()
        => await Assert.ThrowsAsync<ServiceUnauthorizedException>(
            () => CreateClient(new(HttpStatusCode.Unauthorized)).GetProfileAsync("token", default));

    private static SuuntoClient CreateClient(HttpResponseMessage response)
        => new(new HttpClient(new StubHttpHandler(_ => response)), new SuuntoParser(NullLogger<SuuntoParser>.Instance));
}
