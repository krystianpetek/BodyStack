using System.Runtime.CompilerServices;
using System.Text.Json;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Integrations.Suunto;

/// <summary>Reads Suunto's answers. Exports have one JSON object per line.</summary>
public sealed class SuuntoParser(ILogger<SuuntoParser> logger)
{
    private const double JoulesPerKilocalorie = 4184;
    private const double SecondsPerMinute = 60;
    private const double KelvinAtZeroCelsius = 273.15;

    /// <summary>The largest offset .NET accepts.</summary>
    private const double MaxOffsetMinutes = 14 * 60;

    public async Task<IReadOnlyList<ActivitySample>> ParseActivityAsync(Stream ndjson, CancellationToken cancellationToken)
    {
        // The export can repeat an interval, which must not count twice.
        var samples = new Dictionary<DateTimeOffset, ActivitySample>();

        await foreach (var (timestamp, data) in ReadEntriesAsync(ndjson, cancellationToken))
        {
            samples.TryAdd(timestamp, new ActivitySample(
                timestamp,
                (GetNumber(data, "energyConsumption") ?? 0) / JoulesPerKilocalorie,
                (int)(GetNumber(data, "stepCount") ?? 0),
                GetNumber(data, "hr"),
                GetNumber(data, "hrv")));
        }

        return samples.Values.OrderBy(s => s.Start).ToList();
    }

    public async Task<IReadOnlyList<SleepSession>> ParseSleepAsync(Stream ndjson, CancellationToken cancellationToken)
    {
        // The export holds several snapshots of the same sleep. The longest one is the most complete.
        var sessions = new Dictionary<(double Id, bool IsNap), SleepSession>();

        await foreach (var (timestamp, data) in ReadEntriesAsync(ndjson, cancellationToken))
        {
            var isNap = data.TryGetProperty("isNap", out var nap) && nap.ValueKind == JsonValueKind.True;
            var key = (GetNumber(data, "sleepId") ?? timestamp.ToUnixTimeSeconds(), isNap);
            var session = ParseSleep(timestamp, data, isNap);

            if (!sessions.TryGetValue(key, out var known) || session.Duration > known.Duration)
            {
                sessions[key] = session;
            }
        }

        return sessions.Values.Where(s => s.Duration > TimeSpan.Zero).OrderBy(s => s.Start).ToList();
    }

    public async Task<IReadOnlyList<Workout>> ParseWorkoutsAsync(Stream json, CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(json, cancellationToken: cancellationToken);

        var workouts = new List<Workout>();
        foreach (var element in document.RootElement.GetProperty("payload").EnumerateArray())
        {
            try
            {
                workouts.Add(ParseWorkout(element));
            }
            catch (Exception ex) when (IsBadData(ex))
            {
                logger.LogWarning(ex, "Skipped a Suunto workout that could not be read");
            }
        }

        return workouts.OrderBy(w => w.Start).ToList();
    }

    public async Task<BodyProfile> ParseProfileAsync(Stream json, CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(json, cancellationToken: cancellationToken);
        var payload = document.RootElement.GetProperty("payload");

        var birthDate = DateTimeOffset.FromUnixTimeMilliseconds(payload.GetProperty("birthdate").GetInt64());
        var profile = new BodyProfile(
            WeightKg: payload.GetProperty("weight").GetDouble() / 1000,
            HeightCm: payload.GetProperty("height").GetDouble(),
            BirthDate: DateOnly.FromDateTime(birthDate.UtcDateTime),
            Gender: payload.GetProperty("gender").GetString() ?? "");

        return profile is { WeightKg: > 0, HeightCm: > 0 }
            ? profile
            : throw new JsonException("The Suunto profile has no weight or height.");
    }

    private static SleepSession ParseSleep(DateTimeOffset start, JsonElement data, bool isNap)
    {
        var (deep, light, rem) = (GetTime("deepSleepDuration"), GetTime("lightSleepDuration"), GetTime("remSleepDuration"));

        // A sleep without any stage was not measured in stages. One stage of 0 beside others is a real 0.
        var hasStages = deep > TimeSpan.Zero || light > TimeSpan.Zero || rem > TimeSpan.Zero;

        return new SleepSession(start, GetTime("duration") ?? TimeSpan.Zero, isNap)
        {
            AverageHrv = PositiveOrNull(GetNumber(data, "avgHrv")),
            LowestHeartRate = PositiveOrNull(GetNumber(data, "hrMin")) * SecondsPerMinute,
            AverageHeartRate = PositiveOrNull(GetNumber(data, "hrAvg")) * SecondsPerMinute,
            Deep = hasStages ? deep : null,
            Light = hasStages ? light : null,
            Rem = hasStages ? rem : null,
            Awake = GetTime("wakeAfterSleepOnsetDuration"),
            FallingAsleep = GetTime("sleepOnsetLatencyDuration"),
        };

        TimeSpan? GetTime(string name) => GetNumber(data, name) is >= 0 and var seconds ? TimeSpan.FromSeconds(seconds) : null;
    }

    private static Workout ParseWorkout(JsonElement element)
    {
        var heartRate = element.TryGetProperty("hrdata", out var hrData) && hrData.ValueKind == JsonValueKind.Object
            ? hrData
            : default(JsonElement?);

        return new Workout(
            Id: element.GetProperty("workoutKey").GetString()!.Replace("\0", ""), // PostgreSQL cannot store it
            Type: SuuntoWorkoutTypes.GetKey((int)(GetNumber(element, "activityId") ?? -1)),
            Start: DateTimeOffset.FromUnixTimeMilliseconds(element.GetProperty("startTime").GetInt64()),
            Duration: TimeSpan.FromSeconds(element.GetProperty("totalTime").GetDouble()),
            Kilocalories: PositiveOrNull(GetNumber(element, "energyConsumption")),
            DistanceMeters: PositiveOrNull(GetNumber(element, "totalDistance")),
            AscentMeters: PositiveOrNull(GetNumber(element, "totalAscent")),
            DescentMeters: PositiveOrNull(GetNumber(element, "totalDescent")),
            AverageHeartRate: heartRate is { } average ? PositiveOrNull(GetNumber(average, "workoutAvgHR")) : null,
            MaxHeartRate: heartRate is { } max ? PositiveOrNull(GetNumber(max, "workoutMaxHR")) : null,
            HeartRateZones: ParseHeartRateZones(element))
        {
            UtcOffset = GetNumber(element, "timeOffsetInMinutes") is { } minutes && Math.Abs(minutes) <= MaxOffsetMinutes
                ? TimeSpan.FromMinutes(Math.Round(minutes))
                : null,
            TrainingStressScore = element.TryGetProperty("tss", out var tss) && tss.ValueKind == JsonValueKind.Object
                ? PositiveOrNull(GetNumber(tss, "trainingStressScore"))
                : null,
            AverageTemperature = ParseTemperature(element),
        };
    }

    private static double? ParseTemperature(JsonElement workout)
    {
        if (!workout.TryGetProperty("extensions", out var extensions) || extensions.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        // Suunto writes temperatures in kelvins in some places. No workout is hotter than 100 degrees Celsius.
        return extensions.EnumerateArray()
            .Where(extension => extension.ValueKind == JsonValueKind.Object)
            .Select(extension => GetNumber(extension, "avgTemperature"))
            .FirstOrDefault(value => value is not null) is { } temperature
                ? temperature > 100 ? temperature - KelvinAtZeroCelsius : temperature
                : null;
    }

    private static List<HeartRateZone> ParseHeartRateZones(JsonElement workout)
    {
        var zones = new List<HeartRateZone>();
        if (!workout.TryGetProperty("extensions", out var extensions) || extensions.ValueKind != JsonValueKind.Array)
        {
            return zones;
        }

        foreach (var extension in extensions.EnumerateArray())
        {
            if (!extension.TryGetProperty("zones", out var allZones)
                || allZones.ValueKind != JsonValueKind.Object
                || !allZones.TryGetProperty("heartRate", out var heartRate)
                || heartRate.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            for (var number = 1; number <= 5; number++)
            {
                if (heartRate.TryGetProperty($"zone{number}", out var zone) && zone.ValueKind == JsonValueKind.Object)
                {
                    zones.Add(new HeartRateZone(number, GetNumber(zone, "lowerLimit") ?? 0, GetNumber(zone, "totalTime") ?? 0));
                }
            }
        }

        return zones;
    }

    private async IAsyncEnumerable<(DateTimeOffset Timestamp, JsonElement Data)> ReadEntriesAsync(
        Stream ndjson, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(ndjson);
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            JsonDocument document;
            (DateTimeOffset, JsonElement) entry;
            try
            {
                document = JsonDocument.Parse(line);
                entry = (document.RootElement.GetProperty("timestamp").GetDateTimeOffset(), document.RootElement.GetProperty("entryData"));
            }
            catch (Exception ex) when (IsBadData(ex))
            {
                logger.LogWarning(ex, "Skipped a line of a Suunto export that could not be read");
                continue;
            }

            using (document)
            {
                yield return entry;
            }
        }
    }

    private static bool IsBadData(Exception ex)
        => ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException;

    private static double? GetNumber(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

    private static double? PositiveOrNull(double? value) => value > 0 ? value : null;
}
