using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Application.Weights;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Intervals;
using BodyStack.Server.Domain.Races;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Application.Races;

/// <summary>What somebody tries out. Whatever is left out comes from the saved plan or is suggested.</summary>
public sealed record TriedPlan(int? Seconds, int? CarbohydrateDayBefore, int? Gels, int? GelGrams);

/// <summary>Brings a race together with what is known about the person, and works out how far the fuel lasts.</summary>
public sealed class RacePlanner(
    RaceStore races,
    WatchHistory history,
    SuuntoWatch suunto,
    WeightStore weights,
    DayReader days,
    PlannedRaces planned,
    IntervalsHistory intervals,
    DemoAnswers demo,
    TimeProvider clock)
{
    private const int RunDays = 365;
    private const int NightDays = 90;
    private const int MealDays = 28;

    /// <summary>With fewer days of meals than this, nobody can say what is usual.</summary>
    private const int FewestMealDays = 7;

    // Only starting points, for people about whom too little is known.
    private const double CarbohydratePerKilogram = 5;
    private const double FatPerKilogram = 1.2;
    private const double UnknownSecondsPerKilometer = 390;
    private const double UnknownKilograms = 70;

    private const int StepSeconds = 300;
    private const int StepGrams = 25;

    /// <summary>What is known about the person, whatever the race and the plan are.</summary>
    /// <param name="Runner">With a made-up body mass when <paramref name="IsWeightKnown"/> is false.</param>
    /// <param name="WeighedOn">Null when the body mass is not from a weigh-in.</param>
    private sealed record Person(Runner Runner, bool IsWeightKnown, DateOnly? WeighedOn, (double Carbohydrate, double Fat)? UsualFood, UpdatesView Updates);

    /// <param name="raceId">Left out, it is the next race, or the last one when all are over.</param>
    /// <returns>Null when the account has no race yet.</returns>
    /// <exception cref="RaceNotFoundException">The account has no race with this id.</exception>
    public async Task<RacePlanView?> PlanAsync(Account account, Guid? raceId, TriedPlan tried, CancellationToken cancellationToken)
    {
        var all = await races.GetAllAsync(account, cancellationToken);
        var today = DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());
        var race = raceId is { } id
            ? all.FirstOrDefault(r => r.Id == id) ?? throw new RaceNotFoundException()
            : all.FirstOrDefault(r => r.Date >= today) ?? all.LastOrDefault();
        if (race is null)
        {
            return null;
        }

        // The same for every move of a slider.
        var person = await demo.GetAsync(account, "runner", () => ReadPersonAsync(account, today, cancellationToken), cancellationToken);
        return Plan(race, tried, await planned.GetTargetAsync(account.Id, race.Id, cancellationToken), person);
    }

    private async Task<Person> ReadPersonAsync(Account account, DateOnly today, CancellationToken cancellationToken)
    {
        // Runs, nights and weights are stored. The watch data adds only the profile, so it is worth waiting for only when
        // nobody would know the body mass without it.
        var weight = (await weights.GetAsync(account.Id, today.AddDays(-RunDays), today, cancellationToken)).LastOrDefault();
        var watch = await ReadWatchAsync(account, isNeeded: weight is null, cancellationToken);
        var profile = watch.Data?.Profile;
        var workouts = await history.GetWorkoutsAsync(account, today.AddDays(-RunDays), today, cancellationToken);
        var nights = await history.GetSleepAsync(account, today.AddDays(-NightDays), today, cancellationToken);
        if (watch.CannotAnswer)
        {
            workouts = [.. workouts, .. await ReadOtherRunsAsync(account, workouts, today, cancellationToken)];
        }

        var usual = await ReadUsualFoodAsync(account, today, cancellationToken);

        var kilograms = weight is not null ? (double)weight.Kilograms : profile?.WeightKg is > 0 and var known ? known : (double?)null;
        var restingHeartRate = nights.Where(night => !night.IsNap && night.LowestHeartRate > 0)
            .Select(night => night.LowestHeartRate!.Value).Order().ToList();
        var runner = Runner.From(
            kilograms ?? UnknownKilograms,
            workouts,
            restingHeartRate.Count > 0 ? restingHeartRate[restingHeartRate.Count / 2] : null,
            profile?.GetAge(today),
            profile?.Gender switch { "MALE" => true, "FEMALE" => false, _ => null });
        return new Person(runner, kilograms is not null, weight?.Date, usual, UpdatesView.From((DataSource.Watch, watch.State)));
    }

    /// <param name="target">The time to finish in that intervals.icu says, for a person who has not chosen one here yet.</param>
    private static RacePlanView Plan(Race race, TriedPlan tried, int? target, Person person)
    {
        var (runner, isWeightKnown, weighedOn, usual, updates) = person;
        var route = race.GetRoute();
        var suggested = runner.Pace?.Suggest(route);
        var time = suggested?.Likely
            ?? UnknownSecondsPerKilometer * (route.DistanceMeters + ((10 - (2 * runner.MaleShare)) * route.AscentMeters)) / 1000;
        var saved = race.Plan;
        var plan = new RacePlan(
            tried.Seconds ?? saved?.Seconds ?? target ?? Step(time, StepSeconds),
            tried.CarbohydrateDayBefore ?? saved?.CarbohydrateDayBefore
                ?? Step(usual?.Carbohydrate ?? (CarbohydratePerKilogram * runner.Kilograms), StepGrams),
            tried.Gels ?? saved?.Gels ?? 0,
            tried.GelGrams ?? saved?.GelGrams ?? RacePlan.DefaultGelGrams);

        // One gel every twenty minutes is as much as the body can use.
        var longest = Math.Max(plan.Seconds, Step(1.5 * time, StepSeconds));
        var limits = new PlanLimits(
            Math.Min(plan.Seconds, Math.Max(StepSeconds, Step(0.7 * time, StepSeconds))),
            longest,
            Math.Max(plan.CarbohydrateDayBefore, Step(10 * runner.Kilograms, StepGrams)),
            Math.Max(plan.Gels, Math.Clamp(longest / 1200, 6, 30)));

        return new RacePlanView(
            race.Id,
            plan,
            plan == saved,
            limits,
            suggested,
            isWeightKnown ? Describe(runner, weighedOn, usual?.Carbohydrate) : null,
            isWeightKnown
                ? EstimateView.From(RaceEstimate.Create(route, runner, plan, usual?.Fat / runner.Kilograms ?? FatPerKilogram))
                : null,
            updates,
            target);
    }

    private static int Step(double value, int step) => (int)Math.Round(value / step) * step;

    private static RunnerView Describe(Runner runner, DateOnly? weighedOn, double? usualCarbohydrate)
    {
        var energy = runner.Energy;
        var isEnergyFitted = energy.Kind == FitKind.Fitted;
        return new RunnerView(
            Math.Round(runner.Kilograms, 1),
            weighedOn,
            energy.Kind,
            energy.Runs,
            isEnergyFitted ? Math.Round(energy.PerKilometer * runner.Kilograms, 1) : null,
            isEnergyFitted ? Math.Round(100 * energy.PerMeterOfAscent * runner.Kilograms, 1) : null,
            runner.Pace?.Kind ?? FitKind.Published,
            runner.Pace?.Runs ?? 0,
            (int?)runner.Pace?.SecondsPerKilometer,
            runner.Pace?.Kind == FitKind.Fitted ? (int?)(100 * runner.Pace.SecondsPerMeterOfAscent) : null,
            (int)Math.Round(runner.MaxOxygen),
            runner.MaxOxygenRuns,
            (int?)usualCarbohydrate);
    }

    private async Task<(double Carbohydrate, double Fat)?> ReadUsualFoodAsync(Account account, DateOnly today, CancellationToken cancellationToken)
    {
        // Today is not over yet, so it would make the average too low.
        var eaten = await days.ReadEatenAsync(account, today.AddDays(-MealDays), today.AddDays(-1), cancellationToken);
        var known = eaten.Where(day => day is { Carbohydrate: not null, Fat: not null }).ToList();
        return known.Count < FewestMealDays
            ? null
            : ((double)known.Average(day => day.Carbohydrate!.Value), (double)known.Average(day => day.Fat!.Value));
    }

    /// <summary>
    /// Runs that only intervals.icu knows, for the pace. Their energy is left out, because nobody says what is in it.
    /// </summary>
    private async Task<IEnumerable<WorkoutRecord>> ReadOtherRunsAsync(
        Account account, IReadOnlyList<WorkoutRecord> known, DateOnly today, CancellationToken cancellationToken)
    {
        var others = IntervalsWorkout.WithoutThoseAt(
            known.Select(workout => workout.ToWorkout().Time),
            await intervals.GetWorkoutsAsync(account.Id, today.AddDays(-RunDays), today, cancellationToken));
        return others.Where(workout => Runner.IsRun(workout.Type)).Select(workout => WorkoutRecord.From(
            account.Id,
            workout.Date,
            account.GetTimeZone(),
            new Workout(
                workout.Id,
                workout.Type,
                workout.StartedAt,
                TimeSpan.FromSeconds(workout.DurationSeconds),
                Kilocalories: null,
                workout.DistanceMeters,
                workout.AscentMeters,
                DescentMeters: null,
                workout.AverageHeartRate,
                MaxHeartRate: null,
                HeartRateZones: [])));
    }

    private async Task<WatchReading> ReadWatchAsync(Account account, bool isNeeded, CancellationToken cancellationToken)
    {
        try
        {
            return isNeeded
                ? await suunto.ReadOrWaitAsync(account, cancellationToken)
                : await suunto.ReadAsync(account, cancellationToken);
        }
        catch (ServiceUnavailableException)
        {
            return new WatchReading(null, UpdateState.Failed);
        }
    }
}
