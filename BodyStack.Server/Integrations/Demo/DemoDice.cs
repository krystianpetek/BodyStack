namespace BodyStack.Server.Integrations.Demo;

/// <summary>
/// Chance that always falls the same way for the same date and purpose, so a day of the demo never changes.
/// </summary>
/// <remarks>SplitMix64. Unlike <see cref="Random"/>, neighbouring dates give unrelated numbers.</remarks>
internal sealed class DemoDice(DateOnly date, DemoPurpose purpose)
{
    private ulong _state = ((ulong)date.DayNumber << 8) | (byte)purpose;

    /// <returns>A number from 0 up to, but not including, 1.</returns>
    public double Next()
    {
        _state += 0x9E3779B97F4A7C15;
        var mixed = _state;
        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;
        mixed ^= mixed >> 31;
        return (mixed >> 11) / (double)(1UL << 53);
    }

    public double Between(double from, double to) => from + ((to - from) * Next());

    public bool Chance(double probability) => Next() < probability;
}

/// <summary>Keeps the dice for different parts of one day independent of each other.</summary>
internal enum DemoPurpose : byte
{
    Workout,
    HeartRate,
    Sleep,
    Nap,
    Steps,
    Samples,
    Appetite,
    Gaps,
    Weight,
    Hunger,
}
