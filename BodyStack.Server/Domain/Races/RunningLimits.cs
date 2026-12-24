namespace BodyStack.Server.Domain.Races;

/// <summary>
/// What is possible for a person on foot, from the best runners to a slow walk uphill. Numbers outside of it come from
/// wrong or misleading data, so they are neither used nor shown.
/// </summary>
/// <remarks>Every limit is explained, with its source, in docs/RACE-MODEL.md.</remarks>
internal static class RunningLimits
{
    /// <summary>In kcal per kilogram and kilometre on the flat, resting energy included.</summary>
    private const double LeastPerKilometer = 0.5;
    private const double MostPerKilometer = 1.5;

    /// <summary>In kcal per kilogram and metre of ascent, on top of the flat distance.</summary>
    private const double LeastPerMeter = 0.001;
    private const double MostPerMeter = 0.015;

    /// <summary>On the flat.</summary>
    private const double FastestPerKilometer = 150;
    private const double SlowestPerKilometer = 1200;

    /// <summary>In seconds, on top of the flat distance.</summary>
    private const double SlowestPerMeter = 20;

    /// <summary>How many metres on the flat take as long as a metre of ascent.</summary>
    private const double FewestFlatMeters = 1;
    private const double MostFlatMeters = 20;

    public static bool IsPossibleEnergy(double perKilometer, double perMeterOfAscent)
        => perKilometer is >= LeastPerKilometer and <= MostPerKilometer
            && perMeterOfAscent is >= LeastPerMeter and <= MostPerMeter;

    /// <summary>Whether any possible cost of distance and ascent gives this energy for the whole run.</summary>
    /// <param name="perKilogram">In kcal.</param>
    public static bool IsPossibleRunEnergy(double kilometers, double ascentMeters, double perKilogram)
        => perKilogram >= (LeastPerKilometer * kilometers) + (LeastPerMeter * ascentMeters)
            && perKilogram <= (MostPerKilometer * kilometers) + (MostPerMeter * ascentMeters);

    /// <summary>Whether the published costs, multiplied by this, are still possible: on the flat they are about 0.95 kcal.</summary>
    public static bool IsPossibleScale(double scale) => scale is >= 0.5 and <= 1.6;

    public static bool IsPossiblePace(double secondsPerKilometer) => secondsPerKilometer is >= FastestPerKilometer and <= SlowestPerKilometer;

    public static bool IsPossiblePace(double secondsPerKilometer, double secondsPerMeterOfAscent)
        => IsPossiblePace(secondsPerKilometer)
            && secondsPerMeterOfAscent <= SlowestPerMeter
            && 1000 * secondsPerMeterOfAscent / secondsPerKilometer is >= FewestFlatMeters and <= MostFlatMeters;

    /// <summary>Whether the average climb of a run is no steeper than the steepest slope anybody was measured on.</summary>
    public static bool IsPossibleAscent(double distanceMeters, double ascentMeters)
        => ascentMeters >= 0 && ascentMeters <= RunningCost.MaxSlope * distanceMeters;

    /// <param name="maxOxygen">In ml per kilogram and minute.</param>
    public static bool IsPossibleMaxOxygen(double maxOxygen) => maxOxygen is >= 10 and <= 100;
}
