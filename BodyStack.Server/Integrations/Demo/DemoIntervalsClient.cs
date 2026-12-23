using System.Text.Json;
using BodyStack.Server.Integrations.Intervals;

namespace BodyStack.Server.Integrations.Demo;

/// <summary>
/// Answers with the demo's weights in the format of intervals.icu, so they go through the real parser. Never uses the
/// network. Days without a weighing repeat the last weight, marked as in the real service.
/// </summary>
internal sealed class DemoIntervalsClient(DemoStory story) : IIntervalsClient
{
    public Task<IReadOnlyDictionary<DateOnly, decimal>> GetWeightsAsync(
        string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var weights = story.GetWeights();
        var records = new List<object>();
        decimal? last = null;
        for (var date = story.FirstDay; date <= story.Today; date = date.AddDays(1))
        {
            var isMeasured = weights.TryGetValue(date, out var kilograms);
            last = isMeasured ? kilograms : last;
            if (last is not null && date >= from && date <= to)
            {
                records.Add(new { id = date.ToString("yyyy-MM-dd"), weight = last, tempWeight = !isMeasured });
            }
        }

        return Task.FromResult(IntervalsWeightParser.Parse(JsonSerializer.SerializeToElement(records)));
    }
}
