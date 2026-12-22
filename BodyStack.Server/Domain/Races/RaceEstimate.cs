namespace BodyStack.Server.Domain.Races;

/// <summary>The most likely value, and how far off it can easily be.</summary>
public readonly record struct Likely(double Low, double Value, double High);

/// <param name="Meters">From the start.</param>
/// <param name="Left">Carbohydrate left in the body, in grams. Never below zero.</param>
public readonly record struct StorePoint(double Meters, Likely Left);

/// <summary>Where on the route the store gets low. Null for an end of the range means not before the finish.</summary>
public sealed record RunsLow(double? Early, double Meters, double? Late);

/// <param name="Kilocalories">Energy of the whole race, resting energy included.</param>
/// <param name="CarbohydrateUsed">In grams, from the body and from gels.</param>
/// <param name="Intensity">Share of the oxygen the person could use at most. Above 1 nobody can keep it up.</param>
/// <param name="RunsLowAt">Null when the store most likely lasts to the finish.</param>
/// <param name="CouldRunLowAt">Where the store would get low if things go worse than expected. Null when it lasts even then.</param>
/// <param name="GelsAt">In metres from the start.</param>
public sealed record RaceEstimate(
    double Kilocalories,
    double CarbohydrateUsed,
    double Intensity,
    Likely Start,
    Likely Finish,
    RunsLow? RunsLowAt,
    double? CouldRunLowAt,
    IReadOnlyList<double> GelsAt,
    IReadOnlyList<StorePoint> Store)
{
    /// <summary>
    /// BodyStack's own choice: the store counts as low when less than a tenth of it is left, because legs get heavy
    /// before the store is empty.
    /// </summary>
    public const double LowShare = 0.1;

    /// <summary>What a new study would find instead of the regression: its own error and the spread between studies.</summary>
    /// <remarks>From the deviation of 0.018 and the marginal and conditional R² of 0.39 and 0.85 in Rothschild et al. 2022.</remarks>
    private const double ExchangeRatioDeviation = 0.036;

    private const double MaxOxygenDeviation = 0.1;

    /// <summary>Carbohydrate at breakfast before the race, in grams per kilogram. Guidelines say 1 to 4.</summary>
    private const double BreakfastPerKilogram = 1;

    /// <summary>What is not known exactly. Every value is a difference from the most likely one.</summary>
    private readonly record struct Unknowns(double Energy, double Ratio, double MaxOxygenShare, double Glycogen, double LegMuscle);

    private readonly record struct Course(double[] Left, double Start, double Kilocalories, double Used, double Intensity);

    /// <param name="fatPerKilogram">Eaten in a day, in grams per kilogram of body mass.</param>
    public static RaceEstimate Create(RaceRoute route, Runner runner, RacePlan plan, double fatPerKilogram)
    {
        var pieces = route.GetPieces();
        var gelsAt = Enumerable.Range(1, plan.Gels).Select(gel => pieces.Count * gel / (plan.Gels + 1)).ToList();
        var likely = Run(default);

        // Each unknown is moved up and down alone. Independent errors then add up as squares.
        Unknowns[] deviations =
        [
            new() { Energy = runner.Energy.Deviation },
            new() { Ratio = ExchangeRatioDeviation },
            new() { MaxOxygenShare = MaxOxygenDeviation },
            new() { Glycogen = CarbohydrateStore.GlycogenDeviation },
            new() { LegMuscle = CarbohydrateStore.LegMuscleDeviation },
        ];
        var others = deviations.Select(deviation => (Up: Run(deviation), Down: Run(Opposite(deviation)))).ToList();

        var spreads = Enumerable.Range(0, pieces.Count + 1).Select(i => Spread(course => course.Left[i])).ToArray();
        var limit = likely.Start * LowShare;
        var low = FirstBelow(i => likely.Left[i]);
        var early = FirstBelow(i => likely.Left[i] - spreads[i]);

        return new RaceEstimate(
            likely.Kilocalories,
            likely.Used,
            likely.Intensity,
            Range(likely.Start, spreads[0]),
            Range(likely.Left[^1], spreads[^1]),
            low is { } meters ? new RunsLow(early, meters, FirstBelow(i => likely.Left[i] + spreads[i])) : null,
            low is null ? early : null,
            gelsAt.Select(MetersAt).ToList(),
            likely.Left.Select((left, i) => new StorePoint(MetersAt(i), Range(left, spreads[i]))).ToList());

        double MetersAt(int index) => route.DistanceMeters * index / pieces.Count;

        double? FirstBelow(Func<int, double> left)
            => Enumerable.Range(0, pieces.Count + 1).Where(i => left(i) < limit).Select(i => (double?)MetersAt(i)).FirstOrDefault();

        double Spread(Func<Course, double> value)
            => Math.Sqrt(others.Sum(other => Math.Pow((value(other.Up) - value(other.Down)) / 2, 2)));

        Course Run(Unknowns unknowns) => Follow(pieces, route, runner, plan, fatPerKilogram, gelsAt, unknowns);
    }

    /// <summary>Goes along the route piece by piece, at an even effort.</summary>
    private static Course Follow(
        IReadOnlyList<RoutePiece> pieces, RaceRoute route, Runner runner, RacePlan plan, double fatPerKilogram, List<int> gelsAt, Unknowns unknowns)
    {
        var kilograms = runner.Kilograms;
        var minutes = plan.Seconds / 60.0;
        var published = Runner.PublishedCost(route, plan.Seconds);
        var perKilogram = runner.Energy.For(route, published) * (1 + unknowns.Energy);

        // The published costs only share the energy out between the pieces. An even effort means time goes with energy.
        var running = pieces.Sum(piece => piece.Meters * piece.CostPerMeter);

        var maxOxygen = runner.MaxOxygen * (1 + unknowns.MaxOxygenShare);
        var intensity = perKilogram / minutes / Runner.KilocaloriesPerLiter * 1000 / maxOxygen;
        var habits = new FuelHabits(
            plan.CarbohydrateDayBefore / kilograms, fatPerKilogram, BreakfastPerKilogram * kilograms, runner.Age, runner.MaleShare);
        var gelsPerHour = Math.Min(plan.Gels * plan.GelGrams / (minutes / 60), CarbohydrateUse.MaxFromGelsPerMinute * 60);

        var glycogen = CarbohydrateStore.MuscleGlycogen(habits.CarbohydratePerKilogram) + unknowns.Glycogen;
        var start = CarbohydrateStore.Grams(kilograms, Math.Max(0, glycogen), CarbohydrateStore.LegMuscleShare + unknowns.LegMuscle);

        var left = new double[pieces.Count + 1];
        left[0] = start;
        var (passed, inStomach, used) = (0.0, 0.0, 0.0);
        for (var i = 0; i < pieces.Count; i++)
        {
            inStomach += gelsAt.Count(gel => gel == i) * plan.GelGrams;

            var share = pieces[i].Meters * pieces[i].CostPerMeter / running;
            var ratio = CarbohydrateUse.ExchangeRatio(habits, maxOxygen, Math.Min(intensity, 1), passed + (share * minutes / 2), gelsPerHour);
            var needed = perKilogram * kilograms * share
                * CarbohydrateUse.ShareOfEnergy(ratio + unknowns.Ratio) / CarbohydrateUse.KilocaloriesPerGram;

            var fromGels = Math.Min(needed, Math.Min(inStomach, CarbohydrateUse.MaxFromGelsPerMinute * share * minutes));
            inStomach -= fromGels;
            passed += share * minutes;
            used += needed;
            left[i + 1] = left[i] - needed + fromGels;
        }

        return new Course(left, start, perKilogram * kilograms, used, intensity);
    }

    private static Unknowns Opposite(Unknowns unknowns)
        => new(-unknowns.Energy, -unknowns.Ratio, -unknowns.MaxOxygenShare, -unknowns.Glycogen, -unknowns.LegMuscle);

    private static Likely Range(double value, double spread)
        => new(Math.Max(0, value - spread), Math.Max(0, value), Math.Max(0, value + spread));
}
