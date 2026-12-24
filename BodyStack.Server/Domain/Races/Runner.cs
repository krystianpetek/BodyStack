using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Races;

/// <summary>How much of the model comes from the person's own runs.</summary>
public enum FitKind
{
    /// <summary>Too few runs, so only published values are used.</summary>
    Published,

    /// <summary>The runs do not tell ascent and distance apart in a believable way, so they only move the published values up or down.</summary>
    Scaled,

    /// <summary>Both the cost of a kilometre and of a metre of ascent come from the runs.</summary>
    Fitted,
}

/// <summary>Energy per kilogram of body mass, resting energy included.</summary>
/// <param name="Runs">How many runs it comes from.</param>
/// <param name="Deviation">How far a single run usually is from the model, as a share.</param>
public sealed record EnergyFit(FitKind Kind, int Runs, double Scale, double PerKilometer, double PerMeterOfAscent, double Deviation)
{
    /// <returns>In kcal per kilogram.</returns>
    public double For(RaceRoute route, double publishedCost)
        => Kind == FitKind.Fitted
            ? (PerKilometer * route.DistanceMeters / 1000) + (PerMeterOfAscent * route.AscentMeters)
            : Scale * publishedCost;
}

/// <summary>Time as a function of distance and ascent, at the person's usual training pace.</summary>
/// <param name="EquivalentRuns">Every run as the flat distance that would have taken as long, with its time.</param>
public sealed record PaceFit(
    FitKind Kind, int Runs, double SecondsPerKilometer, double SecondsPerMeterOfAscent, IReadOnlyList<(double Kilometers, double Seconds)> EquivalentRuns)
{
    /// <summary>Riegel 1977: time grows with distance to this power, because nobody keeps the pace of a short run on a long one.</summary>
    /// <remarks>It comes from world records, and is right for the best runners.</remarks>
    private const double SmallFatigue = 1.06;

    /// <summary>Blythe and Király 2016: the median of ordinary British runners, who slow down more.</summary>
    private const double UsualFatigue = 1.12;

    private const double ShortestComparedKilometers = 5;

    /// <summary>What the person's own runs say about this route.</summary>
    /// <returns>Null when none of the runs is long enough to compare with.</returns>
    public FinishTime? Suggest(RaceRoute route)
    {
        var race = ToFlat(route.DistanceMeters / 1000, route.AscentMeters);
        var runs = EquivalentRuns.Where(run => run.Kilometers >= ShortestComparedKilometers).ToList();
        if (runs.Count < Runner.FewestRuns)
        {
            return null;
        }

        // Between the best tenth of the runs and an ordinary one: a race is run harder than most training. Nobody knows
        // how quickly this person tires, so each end takes the exponent that moves it further out.
        var fast = runs.Select(run => run.Seconds * Math.Min(Longer(run, SmallFatigue), Longer(run, UsualFatigue))).Quantile(0.1);
        var slow = runs.Select(run => run.Seconds * Math.Max(Longer(run, SmallFatigue), Longer(run, UsualFatigue))).Quantile(0.5);
        return new FinishTime((int)fast, (int)((fast + slow) / 2), (int)slow);

        double Longer((double Kilometers, double Seconds) run, double fatigue) => Math.Pow(race / run.Kilometers, fatigue);
    }

    public double ToFlat(double kilometers, double ascentMeters)
        => kilometers + (ascentMeters * SecondsPerMeterOfAscent / SecondsPerKilometer);
}

public sealed record FinishTime(int Fast, int Likely, int Slow);

/// <summary>The person who will run, as far as their data can tell.</summary>
/// <param name="MaxOxygen">Aerobic capacity in ml of oxygen per kilogram and minute.</param>
/// <param name="MaxOxygenRuns">How many runs it was worked out from. Zero when it is only typical for the age and sex.</param>
public sealed record Runner(
    double Kilograms, double Age, double MaleShare, EnergyFit Energy, PaceFit? Pace, double MaxOxygen, int MaxOxygenRuns)
{
    /// <summary>With fewer runs than this, nothing is worked out from them.</summary>
    public const int FewestRuns = 5;

    /// <summary>With fewer runs than this, ascent and distance are not told apart.</summary>
    public const int FewestRunsForAscent = 8;

    /// <summary>1 MET, the usual resting energy per kilogram and hour, in kcal.</summary>
    public const double RestingPerHour = 1;

    /// <summary>Energy in kcal that the body gets out of a litre of oxygen while it burns mostly carbohydrate.</summary>
    public const double KilocaloriesPerLiter = 4.95;

    public const double RestingOxygen = 3.5;

    // Minetti et al. 2002: 3.40 with a deviation of 0.24 J per kilogram and metre between runners on the level.
    private const double PublishedDeviation = 0.24 / 3.40;
    private const double SmallestDeviation = 0.03;

    private const double ShortestKilometers = 3;

    private static readonly string[] RunningTypes = ["running", "trail_running"];

    /// <param name="workouts">Any kind, from about the last year. Only the runs are used, and only with possible numbers.</param>
    /// <param name="restingHeartRate">Null when the watch did not measure any night.</param>
    /// <param name="age">Null when it is not known.</param>
    /// <param name="isMale">Null when it is not known.</param>
    public static Runner From(
        double kilograms, IReadOnlyList<WorkoutRecord> workouts, double? restingHeartRate, int? age, bool? isMale)
    {
        var runs = workouts.Where(IsUsableRun).ToList();
        var years = age ?? 40;
        var maleShare = isMale switch { true => 1, false => 0, null => 0.5 };
        var withEnergy = runs.Where(run => HasPossibleEnergy(run, kilograms)).ToList();
        var measured = MeasureMaxOxygen(withEnergy, restingHeartRate, MaxHeartRate(workouts, years), kilograms);

        return new Runner(
            kilograms, years, maleShare, FitEnergy(withEnergy, kilograms), FitPace(runs, maleShare),
            measured.Count >= FewestRuns ? measured.Quantile(0.5) : TypicalMaxOxygen(years, maleShare),
            measured.Count >= FewestRuns ? measured.Count : 0);
    }

    public static bool IsRun(string type) => RunningTypes.Contains(type);

    private static bool IsUsableRun(WorkoutRecord workout)
        => IsRun(workout.Type)
            && workout.DistanceMeters >= ShortestKilometers * 1000
            && workout.AscentMeters is { } ascent
            && RunningLimits.IsPossibleAscent(workout.DistanceMeters.Value, ascent)
            && RunningLimits.IsPossiblePace(workout.DurationSeconds / (workout.DistanceMeters.Value / 1000));

    private static bool HasPossibleEnergy(WorkoutRecord run, double kilograms)
        => run.Kilocalories is { } energy
            && RunningLimits.IsPossibleRunEnergy(run.DistanceMeters!.Value / 1000, run.AscentMeters!.Value, energy / kilograms);

    private static EnergyFit FitEnergy(List<WorkoutRecord> runs, double kilograms)
    {
        if (runs.Count < FewestRuns)
        {
            return new EnergyFit(FitKind.Published, runs.Count, 1, 0, 0, PublishedDeviation);
        }

        if (FitAscent(runs.Select(run => (run.DistanceMeters!.Value / 1000, run.AscentMeters!.Value, run.Kilocalories!.Value / kilograms)).ToList())
                is { } fit
            && RunningLimits.IsPossibleEnergy(fit.PerKilometer, fit.PerMeter))
        {
            return new EnergyFit(
                FitKind.Fitted, runs.Count, 1, fit.PerKilometer, fit.PerMeter, Math.Max(SmallestDeviation, fit.RelativeDeviation));
        }

        var ratios = runs
            .Select(run => (Run: run, Route: RaceRoute.FromTotals(run.DistanceMeters!.Value, run.AscentMeters!.Value)))
            .Where(run => run.Route is not null)
            .Select(run => run.Run.Kilocalories!.Value / kilograms / PublishedCost(run.Route!, run.Run.DurationSeconds))
            .Where(RunningLimits.IsPossibleScale)
            .ToList();
        if (ratios.Count < FewestRuns)
        {
            return new EnergyFit(FitKind.Published, ratios.Count, 1, 0, 0, PublishedDeviation);
        }

        var scale = ratios.Quantile(0.5);
        var deviation = Math.Sqrt(ratios.Average(ratio => Math.Pow((ratio / scale) - 1, 2)));
        return new EnergyFit(FitKind.Scaled, ratios.Count, scale, 0, 0, Math.Max(PublishedDeviation / 2, deviation));
    }

    /// <returns>Null when the runs cannot tell what ascent costs.</returns>
    private static Regression? FitAscent(IReadOnlyList<(double Kilometers, double Ascent, double Value)> runs)
        => runs.Count >= FewestRunsForAscent && Regression.CanTellAscent(runs) && Regression.Fit(runs) is { KnowsAscent: true } fit ? fit : null;

    /// <returns>In kcal per kilogram, with resting energy for the whole time.</returns>
    internal static double PublishedCost(RaceRoute route, double seconds)
        => (route.GetPieces().Sum(piece => piece.Meters * piece.CostPerMeter) / RunningCost.JoulesPerKilocalorie)
            + (RestingPerHour * seconds / 3600);

    private static PaceFit? FitPace(List<WorkoutRecord> runs, double maleShare)
    {
        var points = runs.Select(run => (Kilometers: run.DistanceMeters!.Value / 1000, Ascent: run.AscentMeters!.Value, Seconds: (double)run.DurationSeconds)).ToList();
        if (FitAscent(points) is { } fit && RunningLimits.IsPossiblePace(fit.PerKilometer, fit.PerMeter))
        {
            return Create(FitKind.Fitted, fit.PerKilometer, fit.PerMeter);
        }

        // Scarf 2007: a metre of ascent takes as long as 8 metres on the flat for men, and 10 for women.
        var metersPerMeter = 10 - (2 * maleShare);

        // With a wrong ascent or distance, a run can be possible as it is, but not as the flat run it stands for.
        points = points.Where(run => RunningLimits.IsPossiblePace(run.Seconds / Flat(run))).ToList();
        if (points.Count < FewestRuns)
        {
            return null;
        }

        var perKilometer = points.Sum(run => run.Seconds) / points.Sum(Flat);
        return Create(FitKind.Scaled, perKilometer, perKilometer * metersPerMeter / 1000);

        double Flat((double Kilometers, double Ascent, double Seconds) run) => run.Kilometers + (run.Ascent * metersPerMeter / 1000);

        PaceFit Create(FitKind kind, double secondsPerKilometer, double secondsPerMeter)
        {
            var empty = new PaceFit(kind, points.Count, secondsPerKilometer, secondsPerMeter, []);
            var flat = points.Select(run => (Kilometers: empty.ToFlat(run.Kilometers, run.Ascent), run.Seconds));
            return empty with { EquivalentRuns = flat.Where(run => RunningLimits.IsPossiblePace(run.Seconds / run.Kilometers)).ToList() };
        }
    }

    /// <summary>The highest measured heart rate, but never lower than what is usual for the age.</summary>
    /// <remarks>Tanaka et al. 2001. The third highest is used, so that one or two wrong readings do not matter.</remarks>
    private static double MaxHeartRate(IEnumerable<WorkoutRecord> workouts, double age)
        => Math.Max(
            208 - (0.7 * age),
            workouts.Select(workout => workout.MaxHeartRate ?? 0).OrderDescending().Skip(2).FirstOrDefault());

    /// <summary>
    /// Swain et al. 1998: between rest and maximum, heart rate and oxygen go up together. So every run at a known heart
    /// rate and energy points at the oxygen the person could use at most.
    /// </summary>
    private static List<double> MeasureMaxOxygen(
        IEnumerable<WorkoutRecord> runs, double? restingHeartRate, double maxHeartRate, double kilograms)
    {
        if (restingHeartRate is not { } resting || resting >= maxHeartRate)
        {
            return [];
        }

        var measured = new List<double>();
        foreach (var run in runs.Where(run => run.AverageHeartRate > 0))
        {
            var oxygen = run.Kilocalories!.Value / kilograms / (run.DurationSeconds / 60.0) / KilocaloriesPerLiter * 1000;
            var effort = ((100 * (run.AverageHeartRate!.Value - resting) / (maxHeartRate - resting)) - 1.5) / 103;
            if (effort is >= 0.4 and <= 1)
            {
                measured.Add(RestingOxygen + ((oxygen - RestingOxygen) / effort));
            }
        }

        return measured.Where(RunningLimits.IsPossibleMaxOxygen).ToList();
    }

    /// <summary>
    /// The median of the FRIEND registry (Kaminsky et al. 2015) at 25 and at 75 years, and an even decline by a fixed
    /// share a year in between.
    /// </summary>
    private static double TypicalMaxOxygen(double age, double maleShare)
    {
        var decades = (Math.Clamp(age, 20, 80) - 25) / 50;
        var men = 48.0 * Math.Pow(24.4 / 48.0, decades);
        var women = 37.6 * Math.Pow(18.3 / 37.6, decades);
        return (men * maleShare) + (women * (1 - maleShare));
    }
}
