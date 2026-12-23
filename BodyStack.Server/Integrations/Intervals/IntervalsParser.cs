using System.Globalization;
using System.Text.Json;
using BodyStack.Server.Domain.Intervals;
using BodyStack.Server.Domain.Races;
using BodyStack.Server.Domain.Weights;

namespace BodyStack.Server.Integrations.Intervals;

/// <summary>One day of wellness. The weight is kept apart, because the person's own weights win over it.</summary>
public sealed record IntervalsWellness(IntervalsDay Day, decimal? Kilograms);

/// <summary>
/// Reads the lists that intervals.icu answers with. A value that makes no sense is taken for a missing one, and a record
/// without what it cannot do without is skipped.
/// </summary>
public static class IntervalsParser
{
    /// <summary>The only fields asked for. The id of a wellness record is its date.</summary>
    public const string WellnessFields =
        "id,weight,tempWeight,kcalConsumed,protein,fatTotal,carbohydrates,sleepSecs,hrv,restingHR,tempRestingHR";

    /// <summary>Never the route, which could be asked for in the same way.</summary>
    public const string ActivityFields =
        "id,type,start_date,moving_time,elapsed_time,distance,total_elevation_gain,average_heartrate,calories";

    public const string EventFields = "id,category,type,name,start_date_local,distance,distance_target,time_target,moving_time";

    /// <summary>The three importances a race can have there.</summary>
    public const string RaceCategories = "RACE_A,RACE_B,RACE_C";

    private const int MaxKilocalories = 20_000;
    private const int MaxGrams = 3_000;
    private const int SecondsInDay = 24 * 3600;

    /// <remarks>
    /// On days without a measurement intervals.icu repeats an earlier weight or resting heart rate and marks it with
    /// tempWeight or tempRestingHR. Such a value was never measured, so it is skipped.
    /// See https://forum.intervals.icu/t/weight-and-resting-hr-display-update/112975.
    /// </remarks>
    /// <exception cref="JsonException">The answer is not a list.</exception>
    public static IReadOnlyList<IntervalsWellness> ParseWellness(JsonElement answer)
    {
        var days = new Dictionary<DateOnly, IntervalsWellness>();
        foreach (var record in Records(answer))
        {
            if (DateOnly.TryParseExact(Text(record, "id"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                var kilocalories = Whole(record, "kcalConsumed", 1, MaxKilocalories);
                var day = new IntervalsDay
                {
                    Date = date,
                    Kilocalories = kilocalories,
                    Protein = Grams(record, "protein"),
                    Fat = Grams(record, "fatTotal"),
                    Carbohydrate = Grams(record, "carbohydrates"),
                    SleepSeconds = Whole(record, "sleepSecs", 1, SecondsInDay),
                    Hrv = Number(record, "hrv", 1, 500),
                    RestingHeartRate = IsTrue(record, "tempRestingHR") ? null : Whole(record, "restingHR", 20, 220),
                };
                var weight = IsTrue(record, "tempWeight") ? null : Number(record, "weight", 0, 1000);
                days[date] = new IntervalsWellness(
                    day, weight is { } kilograms && WeightRecord.IsSensible((decimal)kilograms) ? WeightRecord.Round((decimal)kilograms) : null);
            }
        }

        return [.. days.Values];
    }

    /// <summary>What came to intervals.icu from Strava may not be passed on, and arrives without a start. It is skipped.</summary>
    /// <exception cref="JsonException">The answer is not a list.</exception>
    public static IReadOnlyList<IntervalsWorkout> ParseActivities(JsonElement answer)
    {
        var workouts = new Dictionary<string, IntervalsWorkout>();
        foreach (var record in Records(answer))
        {
            if (Id(record) is { } id
                && DateTimeOffset.TryParse(
                    Text(record, "start_date"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var start)
                && (Whole(record, "moving_time", 1, 7 * SecondsInDay) ?? Whole(record, "elapsed_time", 1, 7 * SecondsInDay)) is { } seconds)
            {
                workouts[id] = new IntervalsWorkout
                {
                    Id = id,
                    Type = IntervalsWorkoutTypes.GetKey(Text(record, "type")),
                    StartedAt = start,
                    DurationSeconds = seconds,
                    Kilocalories = Whole(record, "calories", 1, 50_000),
                    DistanceMeters = Number(record, "distance", 1, 10_000_000),
                    AscentMeters = Number(record, "total_elevation_gain", 1, 100_000),
                    AverageHeartRate = Number(record, "average_heartrate", 20, 250),
                };
            }
        }

        return [.. workouts.Values];
    }

    /// <exception cref="JsonException">The answer is not a list.</exception>
    public static IReadOnlyList<PlannedRace> ParseEvents(JsonElement answer)
    {
        var races = new Dictionary<string, PlannedRace>();
        foreach (var record in Records(answer))
        {
            if (Id(record) is { } id
                && Text(record, "category") is { } category && RaceCategories.Split(',').Contains(category)
                && IntervalsWorkoutTypes.MayBeRun(Text(record, "type"))
                && DateTime.TryParse(Text(record, "start_date_local"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
            {
                races[id] = new PlannedRace
                {
                    Id = id,
                    Name = CleanName(Text(record, "name")),
                    Date = DateOnly.FromDateTime(start),
                    DistanceMeters = Number(record, "distance", RaceRoute.MinMeters, RaceRoute.MaxMeters)
                        ?? Number(record, "distance_target", RaceRoute.MinMeters, RaceRoute.MaxMeters),

                    // The planned time of a race is entered there as the time in motion.
                    TargetSeconds = Whole(record, "time_target", 60, RacePlan.MaxSeconds) ?? Whole(record, "moving_time", 60, RacePlan.MaxSeconds),
                };
            }
        }

        return [.. races.Values];
    }

    private static IEnumerable<JsonElement> Records(JsonElement answer)
        => answer.ValueKind == JsonValueKind.Array
            ? answer.EnumerateArray().Where(record => record.ValueKind == JsonValueKind.Object)
            : throw new JsonException("Expected a list.");

    /// <summary>Activities have a text for an id, and events a number.</summary>
    private static string? Id(JsonElement record)
        => record.TryGetProperty("id", out var id)
            && (id.ValueKind == JsonValueKind.Number ? id.GetRawText() : Text(record, "id")) is { Length: > 0 and <= IntervalsWorkout.MaxIdLength } text
            && !text.Any(char.IsControl)
                ? text
                : null;

    private static string CleanName(string? name)
    {
        var clean = new string((name ?? "").Select(letter => char.IsControl(letter) ? ' ' : letter).ToArray()).Trim();
        if (clean.Length <= Race.MaxNameLength)
        {
            return clean;
        }

        // Half of a letter made of two parts could not be stored.
        var end = char.IsHighSurrogate(clean[Race.MaxNameLength - 1]) ? Race.MaxNameLength - 1 : Race.MaxNameLength;
        return clean[..end].TrimEnd();
    }

    private static string? Text(JsonElement record, string name)
        => record.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool IsTrue(JsonElement record, string name)
        => record.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static double? Number(JsonElement record, string name, double min, double max)
        => record.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetDouble(out var number) && number >= min && number <= max
                ? number
                : null;

    private static int? Whole(JsonElement record, string name, int min, int max)
        => Number(record, name, min, max) is { } number ? (int)Math.Round(number, MidpointRounding.AwayFromZero) : null;

    private static decimal? Grams(JsonElement record, string name)
        => Number(record, name, 0.05, MaxGrams) is { } grams ? Math.Round((decimal)grams, 1, MidpointRounding.AwayFromZero) : null;
}
