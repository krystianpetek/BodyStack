using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Races;

namespace BodyStack.Server.Application.Races;

/// <param name="Heights">Metres above the sea at even distances from the start to the finish. Null without a profile.</param>
public sealed record RaceView(Guid Id, string Name, DateOnly Date, int DistanceMeters, int AscentMeters, IReadOnlyList<double>? Heights)
{
    public static RaceView From(Race race)
        => new(race.Id, race.Name, race.Date, Round(race.DistanceMeters), Round(race.AscentMeters), race.Heights);

    private static int Round(double meters) => (int)Math.Round(meters, MidpointRounding.AwayFromZero);
}

/// <summary>What a GPX file says about a route. It holds everything that is needed to add the race.</summary>
public sealed record RouteView(double DistanceMeters, int AscentMeters, int DescentMeters, IReadOnlyList<double> Heights)
{
    public static RouteView From(RaceRoute route)
        => new(Math.Round(route.DistanceMeters, 1), (int)Math.Round(route.AscentMeters), (int)Math.Round(route.DescentMeters), route.Heights!);
}

public sealed record PlanLimits(int MinSeconds, int MaxSeconds, int MaxCarbohydrate, int MaxGels);

/// <summary>Where the numbers about the runner come from.</summary>
/// <param name="KilogramsOn">The day of the weight. Null when it comes from the watch's profile.</param>
/// <param name="KcalPerKilometer">Null unless both this and the next come from the person's own runs.</param>
/// <param name="EnergyRuns">Runs behind the energy, without those with impossible numbers. Zero or few when published values are used.</param>
/// <param name="FitnessRuns">Runs behind the aerobic capacity. Zero when a typical value for age and sex is used.</param>
/// <param name="UsualCarbohydrate">Average eaten in a day in the last four weeks. Null with too few days.</param>
public sealed record RunnerView(
    double Kilograms,
    DateOnly? KilogramsOn,
    FitKind EnergyFit,
    int EnergyRuns,
    double? KcalPerKilometer,
    double? KcalPer100MetersOfAscent,
    FitKind PaceFit,
    int PaceRuns,
    int? SecondsPerKilometer,
    int? SecondsPer100MetersOfAscent,
    int MaxOxygen,
    int FitnessRuns,
    int? UsualCarbohydrate);

public sealed record RangeView(int Low, int Value, int High);

/// <param name="Early">Kilometres, or null at an end of the range that is past the finish.</param>
public sealed record RunsLowView(double? Early, double Kilometer, double? Late);

/// <summary>The store along the route at even distances from the start to the finish, in grams.</summary>
public sealed record StoreView(IReadOnlyList<int> Low, IReadOnlyList<int> Value, IReadOnlyList<int> High);

/// <param name="Intensity">Percent of the oxygen the person could use at most.</param>
public sealed record EstimateView(
    int Kcal,
    int CarbohydrateUsed,
    int Intensity,
    RangeView Start,
    RangeView Finish,
    RunsLowView? RunsLow,
    double? CouldRunLowAt,
    IReadOnlyList<double> GelsAt,
    StoreView Store)
{
    private const int StorePoints = 100;

    public static EstimateView From(RaceEstimate estimate)
    {
        var store = Enumerable.Range(0, StorePoints + 1)
            .Select(i => estimate.Store[(int)Math.Round((double)i * (estimate.Store.Count - 1) / StorePoints)].Left)
            .ToList();
        return new EstimateView(
            Round(estimate.Kilocalories),
            Round(estimate.CarbohydrateUsed),
            Round(100 * estimate.Intensity),
            Range(estimate.Start),
            Range(estimate.Finish),
            estimate.RunsLowAt is { } low ? new RunsLowView(Kilometers(low.Early), Kilometers(low.Meters)!.Value, Kilometers(low.Late)) : null,
            Kilometers(estimate.CouldRunLowAt),
            estimate.GelsAt.Select(meters => Kilometers(meters)!.Value).ToList(),
            new StoreView(
                store.Select(left => Round(left.Low)).ToList(),
                store.Select(left => Round(left.Value)).ToList(),
                store.Select(left => Round(left.High)).ToList()));
    }

    private static RangeView Range(Likely value) => new(Round(value.Low), Round(value.Value), Round(value.High));

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static double? Kilometers(double? meters) => meters is { } value ? Math.Round(value / 1000, 1) : null;
}

/// <param name="IsSaved">Whether the plan is the one saved for the race.</param>
/// <param name="Suggested">A realistic time from the person's own runs. Null with too few of them.</param>
/// <param name="Runner">Null when nobody knows the body mass, and then there is no estimate either.</param>
/// <param name="TargetSeconds">The time to finish in from the calendar of intervals.icu, if the race is there and has one.</param>
public sealed record RacePlanView(
    Guid RaceId, RacePlan Plan, bool IsSaved, PlanLimits Limits, FinishTime? Suggested, RunnerView? Runner, EstimateView? Estimate,
    UpdatesView Updates, int? TargetSeconds);
