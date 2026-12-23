using BodyStack.Server.Domain.Races;
using BodyStack.Server.Domain.Watch;
using Xunit;

namespace BodyStack.Server.Tests.Domain.Races;

/// <summary>Each published formula against a number worked out by hand or printed in its paper.</summary>
public class RaceModelTests
{
    private static readonly Runner Average = Runner.From(70, [], null, 35, true);
    private static readonly RacePlan Plan = new(2 * 3600, 350, 0, 25);

    [Theory]
    // The deviation is the one between the runners in Minetti et al. 2002.
    [InlineData(0, 3.40, 0.24)]
    [InlineData(0.45, 18.93, 1.74)]
    [InlineData(-0.20, 1.73, 0.36)]
    [InlineData(-0.45, 3.92, 0.81)]
    public void Running_costs_what_was_measured_on_the_treadmill(double slope, double measured, double deviation)
        => Assert.InRange(RunningCost.PerMeter(slope), measured - deviation, measured + deviation);

    [Fact]
    public void Slopes_steeper_than_the_measured_ones_count_as_the_steepest_of_those()
        => Assert.Equal(RunningCost.PerMeter(0.45), RunningCost.PerMeter(2));

    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(0.85, 0.51)] // 0.6165 g of carbohydrate and 0.24915 g of fat for a litre of oxygen
    [InlineData(0.7, 0.0)]
    public void The_exchange_ratio_gives_the_share_of_carbohydrate(double ratio, double share)
        => Assert.Equal(share, CarbohydrateUse.ShareOfEnergy(ratio), 2);

    [Fact]
    public void The_regression_gives_the_ratio_worked_out_by_hand()
    {
        var habits = new FuelHabits(CarbohydratePerKilogram: 5, FatPerKilogram: 1, BreakfastCarbohydrate: 70, Age: 30, MaleShare: 1);

        // 0.912 + 0.029 - 0.0129 + 0.014 + 0.021 - 0.024 + 0.06 + 0.0328 - 0.036 - 0.065 + 0.00108 - 0.012
        Assert.Equal(0.91998, CarbohydrateUse.ExchangeRatio(habits, maxOxygen: 50, intensity: 0.75, minutes: 60, gelGramsPerHour: 30), 5);
    }

    [Fact]
    public void Harder_running_uses_more_carbohydrate_and_a_long_time_less()
    {
        var habits = new FuelHabits(5, 1, 70, 30, 1);

        Assert.True(Ratio(0.8, 60) > Ratio(0.6, 60));
        Assert.True(Ratio(0.7, 150) < Ratio(0.7, 30));
        Assert.Equal(Ratio(0.7, 180), Ratio(0.7, 600));

        double Ratio(double intensity, double minutes) => CarbohydrateUse.ExchangeRatio(habits, 50, intensity, minutes, 0);
    }

    [Theory]
    [InlineData(6, 460.9, 100.7)]
    [InlineData(8, 506.1, 124.0)]
    [InlineData(10, 635.5, 78.0)]
    [InlineData(15, 635.5, 78.0)]
    public void Muscles_store_what_was_measured_after_eating_that_much(double intake, double measured, double deviation)
        => Assert.InRange(CarbohydrateStore.MuscleGlycogen(intake), measured - deviation, measured + deviation);

    [Fact]
    public void A_typical_runner_stores_as_much_as_in_the_literature()
    {
        // Rapoport 2010: 110 mmol per kilogram of wet muscle, which is 478 of dry, in 45 percent * 0.5 * 70 kg of leg
        // muscle, and 270 mmol per kilogram in a liver of 1.75 kg. The paper turns them into 310 and 85.6 g of glucose.
        // The same units weigh a tenth less as glycogen.
        const double glycogenPerGlucose = 162.14 / 180.16;
        Assert.Equal((310 + 85.6) * glycogenPerGlucose, CarbohydrateStore.Grams(70, 478, 0.225), 3.0);
    }

    [Fact]
    public void The_store_and_what_is_used_are_grams_of_the_same_thing()
    {
        // Burning a mole of glucose units gives about 670 kcal (2,803 kJ), whether they were stored as glycogen or not.
        // So the energy of what the store calls a mole must not be more.
        const double muscleKilograms = 70 * 0.2 * 0.23;
        var gramsPerMole = (CarbohydrateStore.Grams(70, 1000, 0.2) - CarbohydrateStore.Grams(70, 0, 0.2)) / muscleKilograms;

        Assert.InRange(gramsPerMole * CarbohydrateUse.KilocaloriesPerGram, 660, 680);
    }

    [Theory]
    [InlineData(6, 327)] // 70 * (0.025 * 270 + 0.23 * 0.214 * (446.9 or 534.2)) * 0.16214
    [InlineData(8, 375)]
    public void A_race_starts_with_the_store_worked_out_by_hand(double carbohydratePerKilogram, double start)
    {
        var plan = new RacePlan(12_600, (int)(carbohydratePerKilogram * 70), 0, 25);

        var estimate = RaceEstimate.Create(RaceRoute.FromTotals(42_195, 0)!, Average, plan, 1.2);

        Assert.Equal(start, estimate.Start.Value, 1.0);
    }

    [Fact]
    public void A_flat_race_without_own_runs_costs_the_published_energy()
    {
        var estimate = RaceEstimate.Create(RaceRoute.FromTotals(10_000, 0)!, Average, Plan with { Seconds = 3600 }, 1.2);

        // 3.6 J * 10 000 m * 70 kg / 4184, and 70 kcal of rest for an hour.
        Assert.Equal(602.3 + 70, estimate.Kilocalories, 0);
        Assert.Equal(FitKind.Published, Average.Energy.Kind);
        Assert.Equal(0, Average.MaxOxygenRuns);
    }

    [Fact]
    public void Fuel_goes_further_with_more_food_more_gels_and_a_slower_pace()
    {
        var route = RaceRoute.FromTotals(30_000, 800)!;
        var hard = Create(new RacePlan(3 * 3600, 200, 0, 25));

        Assert.NotNull(hard.RunsLowAt);
        Assert.True((Create(new RacePlan(3 * 3600, 500, 0, 25)).RunsLowAt?.Meters ?? 30_000) > hard.RunsLowAt!.Meters);
        Assert.True((Create(new RacePlan(3 * 3600, 200, 4, 25)).RunsLowAt?.Meters ?? 30_000) > hard.RunsLowAt!.Meters);
        Assert.True(Create(new RacePlan(4 * 3600, 200, 0, 25)).CarbohydrateUsed < hard.CarbohydrateUsed);

        RaceEstimate Create(RacePlan plan) => RaceEstimate.Create(route, Average, plan, 1.2);
    }

    [Fact]
    public void The_answer_is_a_range_that_holds_the_likely_value()
    {
        var estimate = RaceEstimate.Create(RaceRoute.FromTotals(30_000, 800)!, Average, new RacePlan(3 * 3600, 300, 2, 25), 1.2);

        Assert.All(estimate.Store, point => Assert.True(point.Left.Low <= point.Left.Value && point.Left.Value <= point.Left.High));
        Assert.True(estimate.Start.High - estimate.Start.Low > 50);
        Assert.True(estimate.RunsLowAt!.Early < estimate.RunsLowAt.Meters);
        Assert.True(estimate.RunsLowAt.Late is null || estimate.RunsLowAt.Late > estimate.RunsLowAt.Meters);
        Assert.Equal([10, 20], estimate.GelsAt.Select(meters => Math.Round(meters / 1000)));
        Assert.Equal(0, estimate.Store[0].Meters);
        Assert.Equal(30_000, estimate.Store[^1].Meters);
    }

    [Fact]
    public void Gels_are_used_at_most_at_one_gram_a_minute()
    {
        var route = RaceRoute.FromTotals(20_000, 0)!;
        var without = RaceEstimate.Create(route, Average, new RacePlan(6000, 300, 0, 25), 1.2);
        var many = RaceEstimate.Create(route, Average, new RacePlan(6000, 300, 60, 100), 1.2);

        // 100 minutes, so 100 g at most, minus a little because more carbohydrate is used when more is eaten.
        Assert.InRange(many.Finish.Value - without.Finish.Value, 70, 100);
    }

    [Fact]
    public void The_cost_of_distance_and_ascent_is_found_in_varied_runs()
    {
        var runs = Enumerable.Range(0, 12).Select(i => Run(6 + (i % 5 * 3), 50 + (i % 4 * 180), kilocaloriesPerKilometer: 72, perMeter: 0.6)).ToList();

        var runner = Runner.From(72, runs, null, 35, true);

        Assert.Equal((FitKind.Fitted, 12), (runner.Energy.Kind, runner.Energy.Runs));
        Assert.Equal(1, runner.Energy.PerKilometer, 6);
        Assert.Equal(0.6 / 72, runner.Energy.PerMeterOfAscent, 6);
        Assert.Equal(330, runner.Pace!.SecondsPerKilometer, 0);
        Assert.Equal(2.5, runner.Pace.SecondsPerMeterOfAscent, 1);
        Assert.Equal(FitKind.Fitted, runner.Pace.Kind);
    }

    [Fact]
    public void Runs_that_are_all_equally_hilly_only_move_the_published_values()
    {
        var runs = Enumerable.Range(5, 12).Select(km => Run(km, km * 10, 80, 0)).ToList();

        var runner = Runner.From(72, runs, null, 35, true);

        Assert.Equal(FitKind.Scaled, runner.Energy.Kind);
        Assert.Equal(FitKind.Scaled, runner.Pace!.Kind);
        var route = RaceRoute.FromTotals(10_000, 100)!;
        Assert.InRange(RaceEstimate.Create(route, runner, Plan with { Seconds = 3300 }, 1.2).Kilocalories, 780, 820);
    }

    [Fact]
    public void Runs_with_the_same_ascent_never_give_a_kilometre_that_costs_nothing()
    {
        // Energy and time have nothing to do with the distance here. The best fit is a kilometre for a few kcal and a few
        // seconds, and a metre of ascent for all the rest.
        var runs = Enumerable.Range(0, 180)
            .Select(i => Run(10 + (i * 37 % 41 / 10.0), 90, 0, 0, seconds: 3600 + (i * 613 % 1800), kilocalories: 600 + (i * 97 % 300)))
            .ToList();

        var runner = Runner.From(74, runs, null, 35, true);

        Assert.Equal((FitKind.Scaled, 180), (runner.Energy.Kind, runner.Energy.Runs));
        Assert.Equal((FitKind.Scaled, 180), (runner.Pace!.Kind, runner.Pace.Runs));
        Assert.InRange(runner.Pace.SecondsPerKilometer, 330, 380);
        var flat = RaceEstimate.Create(RaceRoute.FromTotals(12_000, 0)!, runner, Plan with { Seconds = 4500 }, 1.2);
        Assert.InRange(flat.Kilocalories, 650, 850);
    }

    [Theory]
    [InlineData(90, 0)] // The same ascent: 54 kcal and 225 seconds in every run could come from anything.
    [InlineData(90, 5)]
    [InlineData(0, 10)] // As much ascent in every kilometre
    public void Believable_numbers_are_not_a_fit_when_the_runs_cannot_tell_the_ascent_apart(double ascent, double ascentPerKilometer)
    {
        // The ascent differs a little, as it does between two measurements of the same loop.
        var runs = Enumerable.Range(0, 24)
            .Select(i => (Kilometers: 6 + (i % 5), Error: 1 + ((i % 3 - 1) * 0.05)))
            .Select(run => Run(run.Kilometers, (ascent + (ascentPerKilometer * run.Kilometers)) * run.Error, 72, 0.6))
            .ToList();

        var runner = Runner.From(72, runs, null, 35, true);

        Assert.Equal((FitKind.Scaled, FitKind.Scaled), (runner.Energy.Kind, runner.Pace!.Kind));
    }

    [Theory]
    [InlineData(20, 0.6, 330, 2.5)] // 20 kcal a kilometre is a third of the cheapest walk
    [InlineData(72, 2.5, 330, 2.5)]
    [InlineData(72, 0.02, 330, 2.5)]
    [InlineData(72, 0.6, 140, 2.5)]
    [InlineData(72, 0.6, 330, 9)] // 27 metres on the flat for a metre up
    public void A_fit_is_used_only_when_both_of_its_numbers_are_possible(
        double kilocalories, double perMeter, double seconds, double secondsPerMeter)
    {
        var runs = Enumerable.Range(0, 12).Select(i => (Kilometers: 6 + (i % 5 * 3), Ascent: 150 + (i % 4 * 200)))
            .Select(run => Run(
                run.Kilometers, run.Ascent, kilocalories, perMeter,
                seconds: (int)Math.Round((run.Kilometers * seconds) + (run.Ascent * secondsPerMeter)))).ToList();

        var runner = Runner.From(72, runs, null, 35, true);

        Assert.Equal(kilocalories == 72 && perMeter == 0.6, runner.Energy.Kind == FitKind.Fitted);
        Assert.Equal(seconds == 330 && secondsPerMeter == 2.5, runner.Pace?.Kind == FitKind.Fitted);
        Assert.InRange(runner.Energy.Scale, 0.5, 1.6);
        Assert.True(runner.Pace is null or { SecondsPerKilometer: >= 150 and <= 1200 });
    }

    [Theory]
    [InlineData(65, 10, 160, 0.4)] // The best
    [InlineData(50, 40, 420, 3)]
    [InlineData(110, 80, 480, 5)]
    [InlineData(70, 60, 900, 12)] // Walks, and slowly uphill
    public void Fast_slow_light_and_heavy_people_are_all_possible(
        double kilograms, double kilocaloriesPer100Meters, double seconds, double secondsPerMeter)
    {
        var runs = Enumerable.Range(0, 12).Select(i => (Kilometers: 6 + (i % 5 * 3), Ascent: 20 + (i % 4 * 90)))
            .Select(run => Run(
                run.Kilometers, run.Ascent, kilograms * 0.95, kilocaloriesPer100Meters / 100,
                seconds: (int)Math.Round((run.Kilometers * seconds) + (run.Ascent * secondsPerMeter)))).ToList();

        var runner = Runner.From(kilograms, runs, null, 35, true);

        Assert.Equal((FitKind.Fitted, FitKind.Fitted), (runner.Energy.Kind, runner.Pace!.Kind));
    }

    [Fact]
    public void Runs_with_impossible_numbers_do_not_move_the_published_values()
    {
        var right = Enumerable.Range(0, 6).Select(_ => Run(10, 100, 72, 0)).ToList();
        Runner[] runners =
        [
            Runner.From(72, right, 50, 35, true),
            Runner.From(72, [.. right, .. Enumerable.Range(0, 9).Select(_ => Run(10, 100, 300, 0, seconds: 1200))], 50, 35, true),
            Runner.From(72, [.. right, .. Enumerable.Range(0, 9).Select(_ => Run(10, 4_400, 1, 0, seconds: 3300))], 50, 35, true),
        ];

        Assert.All(runners, runner =>
        {
            Assert.Equal((FitKind.Scaled, 6), (runner.Energy.Kind, runner.Energy.Runs));
            Assert.Equal((FitKind.Scaled, 6), (runner.Pace!.Kind, runner.Pace.Runs));
            Assert.Equal(runners[0].Energy.Scale, runner.Energy.Scale, 9);
            Assert.Equal(runners[0].Pace!.SecondsPerKilometer, runner.Pace.SecondsPerKilometer, 9);
            Assert.Equal(runners[0].MaxOxygen, runner.MaxOxygen, 9);
        });
    }

    [Fact]
    public void Only_impossible_runs_are_as_good_as_none()
    {
        // Ten times the real ascent, and four times the real energy.
        var runs = Enumerable.Range(0, 12).Select(i => Run(8 + (i % 4), 4_000, 290, 0, seconds: 3300)).ToList();

        var runner = Runner.From(72, runs, 50, 35, true);

        Assert.Equal((FitKind.Published, 0), (runner.Energy.Kind, runner.Energy.Runs));
        Assert.Null(runner.Pace);
        Assert.Equal(0, runner.MaxOxygenRuns);
    }

    [Fact]
    public void Too_few_runs_and_other_sports_change_nothing_and_suggest_no_time()
    {
        var workouts = Enumerable.Range(5, 4).Select(km => Run(km, 100, 100, 0))
            .Concat(Enumerable.Range(5, 20).Select(km => Run(km, 100, 100, 0, type: "cycling")))
            .Append(Run(2, 10, 100, 0)).ToList();

        var runner = Runner.From(72, workouts, 50, 35, true);

        Assert.Equal(FitKind.Published, runner.Energy.Kind);
        Assert.Equal(4, runner.Energy.Runs);
        Assert.Null(runner.Pace);
        Assert.Equal(0, runner.MaxOxygenRuns);
    }

    [Fact]
    public void A_realistic_time_is_between_the_best_runs_and_an_ordinary_one()
    {
        // Nine easy runs of 10 km in an hour, and two hard ones in 50 minutes.
        var runs = Enumerable.Repeat(0, 9).Select(_ => Run(10, 0, 72, 0, seconds: 3600))
            .Concat(Enumerable.Repeat(0, 2).Select(_ => Run(10, 0, 72, 0, seconds: 3000))).ToList();

        var time = Runner.From(72, runs, null, 35, true).Pace!.Suggest(RaceRoute.FromTotals(20_000, 0)!)!;

        // Twice as far takes 2 to the power of 1.06 as long for the best runners, and of 1.12 for ordinary ones.
        Assert.Equal(3600 * 2.1735, time.Slow, 0.5 + 3);
        Assert.Equal(3000 * 2.0849, time.Fast, 0.5 + 3);
        Assert.Equal((time.Fast + time.Slow) / 2, time.Likely, 1.0);
    }

    [Fact]
    public void A_race_shorter_than_the_runs_has_a_range_as_well()
    {
        var runs = Enumerable.Repeat(0, 6).Select(_ => Run(10, 0, 72, 0, seconds: 3600)).ToList();

        var time = Runner.From(72, runs, null, 35, true).Pace!.Suggest(RaceRoute.FromTotals(5_000, 0)!)!;

        Assert.Equal(3600 / 2.1735, time.Fast, 3.0);
        Assert.Equal(3600 / 2.0849, time.Slow, 3.0);
    }

    [Fact]
    public void Heart_rate_and_energy_point_at_the_aerobic_capacity()
    {
        // 72 kg at 12 kcal a minute is 33.7 ml of oxygen. Between 50 and 183.5 beats, 145 is 71.2 percent of the reserve,
        // or 67.6 percent of the oxygen reserve. So 3.5 + 30.2 / 0.676 = 48.1.
        var runs = Enumerable.Repeat(0, 6).Select(_ => Run(10, 0, 72, 0, seconds: 3600)).ToList();

        var runner = Runner.From(72, runs, restingHeartRate: 50, age: 35, isMale: true);

        Assert.Equal(48.1, runner.MaxOxygen, 0.2);
        Assert.Equal(6, runner.MaxOxygenRuns);
    }

    private static WorkoutRecord Run(
        double kilometers, double ascent, double kilocaloriesPerKilometer, double perMeter, string type = "running", int? seconds = null,
        double? kilocalories = null) => new()
    {
        Id = Guid.NewGuid().ToString(),
        Type = type,
        DistanceMeters = kilometers * 1000,
        AscentMeters = ascent,
        DurationSeconds = seconds ?? (int)((kilometers * 330) + (ascent * 2.5)),
        Kilocalories = kilocalories ?? (kilometers * kilocaloriesPerKilometer) + (ascent * perMeter),
        AverageHeartRate = 145,
        MaxHeartRate = 165,
    };
}
