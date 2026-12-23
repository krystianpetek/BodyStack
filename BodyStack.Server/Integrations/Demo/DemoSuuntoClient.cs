using System.Text.Json;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Integrations.Suunto;

namespace BodyStack.Server.Integrations.Demo;

/// <summary>Answers with the demo's watch data in Suunto's own format, so it goes through the real parser. Never uses the network.</summary>
internal sealed class DemoSuuntoClient(DemoStory story, SuuntoParser parser) : ISuuntoClient
{
    private const double JoulesPerKilocalorie = 4184;

    /// <summary>Lower limits of the five heart rate zones, in beats per minute. From the second on: 72, 82, 87 and 92% of the maximum.</summary>
    private static readonly int[] ZoneLimits = [94, 135, 154, 164, 173];

    private sealed record PastActivity(DateOnly Today, TimeZoneInfo TimeZone, IReadOnlyList<ActivitySample> Samples);

    // Only the current day changes. Making up a year of samples again every ten minutes would keep visitors waiting.
    private static volatile PastActivity? _past;

    public async Task<IReadOnlyList<ActivitySample>> GetActivityAsync(string token, CancellationToken cancellationToken)
    {
        var past = _past;
        if (past is null || past.Today != story.Today || !past.TimeZone.Equals(story.TimeZone))
        {
            var samples = await ParseAsync(story.GetSamples(story.FirstDay, story.Today.AddDays(-1)), cancellationToken);
            _past = past = new PastActivity(story.Today, story.TimeZone, samples);
        }

        return [.. past.Samples, .. await ParseAsync(story.GetSamples(story.Today, story.Today), cancellationToken)];
    }

    private Task<IReadOnlyList<ActivitySample>> ParseAsync(IEnumerable<DemoSample> samples, CancellationToken cancellationToken)
        => parser.ParseActivityAsync(
            ToLines(samples.Select(sample => new
            {
                timestamp = sample.Start,
                entryData = new
                {
                    hr = ToHertz(sample.HeartRate),
                    stepCount = sample.Steps,
                    energyConsumption = Math.Round(sample.Kilocalories * JoulesPerKilocalorie),
                    hrv = sample.HeartRateVariability,
                },
            })),
            cancellationToken);

    public Task<IReadOnlyList<SleepSession>> GetSleepAsync(string token, CancellationToken cancellationToken)
        => parser.ParseSleepAsync(
            ToLines(story.GetSleep().Select(sleep => new
            {
                timestamp = sleep.Start,
                entryData = new
                {
                    sleepId = sleep.Start.ToUnixTimeSeconds(),
                    duration = (sleep.End - sleep.Start).TotalSeconds,
                    isNap = sleep.IsNap,
                    avgHrv = sleep.Night?.HeartRateVariability,
                    hrMin = ToHertz(sleep.Night?.LowestHeartRate),
                    hrAvg = ToHertz(sleep.Night?.AverageHeartRate),
                    deepSleepDuration = sleep.Night?.Deep.TotalSeconds,
                    lightSleepDuration = sleep.Night?.Light.TotalSeconds,
                    remSleepDuration = sleep.Night?.Rem.TotalSeconds,
                    wakeAfterSleepOnsetDuration = sleep.Night?.Awake.TotalSeconds,
                    sleepOnsetLatencyDuration = sleep.Night?.FallingAsleep.TotalSeconds,
                },
            })),
            cancellationToken);

    public Task<IReadOnlyList<Workout>> GetWorkoutsAsync(string token, CancellationToken cancellationToken)
        => parser.ParseWorkoutsAsync(
            ToJson(new { payload = story.GetWorkouts().Select(entry => ToAnswer(entry.Workout, entry.Start)) }),
            cancellationToken);

    public Task<BodyProfile> GetProfileAsync(string token, CancellationToken cancellationToken)
    {
        var body = DemoPerson.Body;
        return parser.ParseProfileAsync(
            ToJson(new
            {
                payload = new
                {
                    weight = body.WeightKg * 1000,
                    height = body.HeightCm,
                    gender = body.Gender,
                    birthdate = new DateTimeOffset(body.BirthDate, TimeOnly.MinValue, TimeSpan.Zero).ToUnixTimeMilliseconds(),
                },
            }),
            cancellationToken);
    }

    private static object ToAnswer(DemoWorkout workout, DateTimeOffset start) => new
    {
        workoutKey = $"demo-{workout.Date:yyyyMMdd}",
        activityId = workout.SuuntoActivityId,
        startTime = start.ToUnixTimeMilliseconds(),
        timeOffsetInMinutes = start.Offset.TotalMinutes,
        totalTime = workout.Duration.TotalSeconds,
        totalDistance = workout.Kilometers * 1000,
        totalAscent = workout.AscentMeters,
        totalDescent = workout.DescentMeters,
        energyConsumption = workout.Kilocalories,
        tss = new { trainingStressScore = workout.TrainingStressScore },
        hrdata = new
        {
            workoutAvgHR = Math.Round(workout.AverageHeartRate),
            workoutMaxHR = Math.Round(workout.HeartRateByMinute.Max() + 2),
        },
        extensions = new object[]
        {
            new { type = "IntensityExtension", zones = new { heartRate = GetZones(workout) } },
            new { type = "SummaryExtension", avgTemperature = workout.AverageTemperature },
        },
    };

    private static Dictionary<string, object> GetZones(DemoWorkout workout)
    {
        // Everything below the second limit counts as the first zone.
        var minutesByZone = workout.HeartRateByMinute.CountBy(rate => Math.Max(1, ZoneLimits.Count(limit => rate >= limit))).ToDictionary();
        var secondsPerMinute = workout.Duration.TotalSeconds / workout.HeartRateByMinute.Count;

        return Enumerable.Range(1, ZoneLimits.Length).ToDictionary(
            zone => $"zone{zone}",
            object (zone) => new
            {
                lowerLimit = ToHertz(ZoneLimits[zone - 1]),
                totalTime = Math.Round(minutesByZone.GetValueOrDefault(zone) * secondsPerMinute, 1),
            });
    }

    private static double ToHertz(double beatsPerMinute) => Math.Round(beatsPerMinute / 60, 3);

    private static double? ToHertz(double? beatsPerMinute) => beatsPerMinute is { } rate ? ToHertz(rate) : null;

    private static MemoryStream ToJson<T>(T value) => new(JsonSerializer.SerializeToUtf8Bytes(value));

    private static MemoryStream ToLines<T>(IEnumerable<T> entries)
    {
        var stream = new MemoryStream();
        foreach (var entry in entries)
        {
            JsonSerializer.Serialize(stream, entry);
            stream.WriteByte((byte)'\n');
        }

        stream.Position = 0;
        return stream;
    }
}
