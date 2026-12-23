using System.Globalization;
using System.Text.Json;
using BodyStack.Server.Domain.Weights;

namespace BodyStack.Server.Integrations.Intervals;

/// <summary>Reads weights out of a list of wellness records, and nothing else.</summary>
public static class IntervalsWeightParser
{
    /// <summary>The only fields asked for. The id of a wellness record is its date.</summary>
    public const string Fields = "id,weight,tempWeight";

    /// <remarks>
    /// On days without a measurement intervals.icu repeats an earlier weight and marks it with tempWeight. Such a weight
    /// was never measured, so it is skipped. See https://forum.intervals.icu/t/weight-and-resting-hr-display-update/112975.
    /// </remarks>
    /// <exception cref="JsonException">The answer is not a list of records.</exception>
    public static IReadOnlyDictionary<DateOnly, decimal> Parse(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Expected a list of wellness records.");
        }

        var weights = new Dictionary<DateOnly, decimal>();
        foreach (var record in answer.EnumerateArray())
        {
            if (record.ValueKind == JsonValueKind.Object
                && !(record.TryGetProperty("tempWeight", out var carriedOver) && carriedOver.ValueKind == JsonValueKind.True)
                && record.TryGetProperty("id", out var id)
                && id.ValueKind == JsonValueKind.String
                && DateOnly.TryParseExact(id.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                && record.TryGetProperty("weight", out var weight)
                && weight.ValueKind == JsonValueKind.Number
                && weight.TryGetDecimal(out var kilograms)
                && WeightRecord.IsSensible(kilograms))
            {
                weights[date] = WeightRecord.Round(kilograms);
            }
        }

        return weights;
    }
}
