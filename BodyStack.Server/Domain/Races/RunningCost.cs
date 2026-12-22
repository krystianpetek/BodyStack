namespace BodyStack.Server.Domain.Races;

/// <summary>What running costs on a slope, above the energy the body uses at rest.</summary>
/// <remarks>Minetti et al. 2002, doi:10.1152/japplphysiol.01177.2001. See docs/RACE-MODEL.md.</remarks>
public static class RunningCost
{
    /// <summary>The steepest slope that was measured, up and down.</summary>
    public const double MaxSlope = 0.45;

    public const double JoulesPerKilocalorie = 4184;

    /// <param name="slope">Metres up per metre forward. Steeper slopes than the measured ones count as the steepest of those.</param>
    /// <returns>In J per kilogram of body mass and metre.</returns>
    public static double PerMeter(double slope)
    {
        var i = Math.Clamp(slope, -MaxSlope, MaxSlope);
        return (155.4 * Math.Pow(i, 5)) - (30.4 * Math.Pow(i, 4)) - (43.3 * Math.Pow(i, 3)) + (46.3 * i * i) + (19.5 * i) + 3.6;
    }
}
