using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Checks;

/// <summary>All sleep of one night, without naps. Whatever was not measured in the whole night is null.</summary>
/// <param name="Date">The day of waking up.</param>
public sealed record Night(DateOnly Date, double? Hrv, double? LowestHeartRate, double? DeepMinutes, double LengthMinutes)
{
    public double? Get(CheckEffect effect) => effect switch
    {
        CheckEffect.Hrv => Hrv,
        CheckEffect.LowestHeartRate => LowestHeartRate,
        CheckEffect.DeepSleep => DeepMinutes,
        CheckEffect.SleepLength => LengthMinutes,
        _ => throw new ArgumentOutOfRangeException(nameof(effect)),
    };

    /// <summary>Somebody who got up and went back to sleep has several records, which make one night.</summary>
    public static IReadOnlyDictionary<DateOnly, Night> From(IEnumerable<SleepRecord> sleep)
        => sleep.Where(s => !s.IsNap && s.DurationSeconds > 0).GroupBy(s => s.Date).ToDictionary(group => group.Key, group =>
        {
            var parts = group.ToList();
            var seconds = parts.Sum(s => (double)s.DurationSeconds);
            return new Night(
                group.Key,
                IfAll(s => s.AverageHrv, () => parts.Sum(s => s.AverageHrv!.Value * s.DurationSeconds) / seconds),
                IfAll(s => s.LowestHeartRate, () => parts.Min(s => s.LowestHeartRate!.Value)),
                IfAll(s => s.DeepSeconds, () => parts.Sum(s => s.DeepSeconds!.Value) / 60.0),
                seconds / 60);

            double? IfAll(Func<SleepRecord, double?> value, Func<double> together) => parts.All(s => value(s) is not null) ? together() : null;
        });
}
