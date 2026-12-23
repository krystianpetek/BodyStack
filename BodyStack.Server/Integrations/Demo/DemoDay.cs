using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Integrations.Demo;

internal sealed record DemoSleep(DateTimeOffset Start, DateTimeOffset End, bool IsNap = false)
{
    /// <summary>What the watch measured. It measures only the length of a nap.</summary>
    public DemoNight? Night { get; init; }

    public bool Covers(DateTimeOffset moment) => moment >= Start && moment < End;
}

/// <param name="HeartRateVariability">In milliseconds.</param>
/// <param name="LowestHeartRate">In beats per minute.</param>
/// <param name="FallingAsleep">Before the night, and not a part of it. The other times add up to the whole night.</param>
internal sealed record DemoNight(
    double HeartRateVariability,
    double LowestHeartRate,
    double AverageHeartRate,
    TimeSpan Deep,
    TimeSpan Light,
    TimeSpan Rem,
    TimeSpan Awake,
    TimeSpan FallingAsleep);

internal sealed record DemoSample(DateTimeOffset Start, double Kilocalories, int Steps, double HeartRate, double? HeartRateVariability);

internal sealed record DemoMealItem(DemoFood Food, double Grams);

internal sealed record DemoMeal(string Key, DemoName Name, TimeOnly Time, IReadOnlyList<DemoMealItem> Items);

/// <summary>Everything that happens on one date of the demo, whatever the time is now. Depends on nothing but the date.</summary>
internal sealed class DemoDay(DateOnly date, TimeZoneInfo timeZone)
{
    private const double AwakeKilocaloriesPerSample = 2.4;
    private const double KilocaloriesPerStep = 0.04;

    /// <summary>The share of a workout's energy that also shows up in the samples, as with a real Suunto.</summary>
    private const double WorkoutShareInSamples = 0.6;

    private static readonly DemoName Breakfast = new("Śniadanie", "Breakfast");
    private static readonly DemoName SecondBreakfast = new("II śniadanie", "Second breakfast");
    private static readonly DemoName Dinner = new("Obiad", "Dinner");
    private static readonly DemoName Snack = new("Przekąska", "Snack");
    private static readonly DemoName Supper = new("Kolacja", "Supper");

    private readonly bool _isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    public DemoWorkout? Workout { get; } = DemoWorkout.On(date);

    private bool IsWorkoutLate => Workout?.Start.Hour >= 17 && Workout.Start.Add(Workout.Duration) > new TimeOnly(19, 0);

    public DateTimeOffset At(TimeOnly time)
    {
        var local = date.ToDateTime(time);
        return new DateTimeOffset(local, timeZone.GetUtcOffset(local));
    }

    /// <summary>The night that ends on this date. It is longer after a long run and at weekends.</summary>
    public DemoSleep GetNight()
    {
        var dice = new DemoDice(date, DemoPurpose.Sleep);
        var wakeUp = Workout is not null && _isWeekend ? new TimeOnly(7, 0)
            : _isWeekend ? new TimeOnly(7, 30)
            : new TimeOnly(6, 25);
        var end = At(wakeUp.AddMinutes(Math.Round(dice.Between(0, 25))));

        var yesterday = date.AddDays(-1);
        var isAfterLongRun = DemoWorkout.On(yesterday) is { Kind: DemoWorkoutKind.LongRun };
        var hours = 7.1 + (0.7 * DemoRhythm.SleepLength(date));
        hours += _isWeekend ? 0.2 : 0;
        hours += isAfterLongRun ? dice.Between(0.8, 1.2) : 0;
        var start = end.AddMinutes(-Math.Round(hours * 60));

        // The watch comes back on the wrist only after a day without it, so that night starts past midnight.
        var midnight = At(TimeOnly.MinValue);
        if (DemoGaps.WithoutWatch(yesterday) && start < midnight)
        {
            start = midnight.AddMinutes(12);
        }

        return new DemoSleep(start, end) { Night = MeasureNight(end - start, isAfterLongRun, dice) };
    }

    private DemoNight MeasureNight(TimeSpan length, bool isAfterLongRun, DemoDice dice)
    {
        // Eating far too little costs a few milliseconds of HRV the next night. How late the training was does not matter.
        var deficit = new DemoDay(date.AddDays(-1), timeZone).GetDeficit();
        var strain = Math.Clamp((deficit - 350) / 300, 0, 1);
        var variability = 63 + (3 * DemoRhythm.Season(date, topDay: 180)) + (13 * DemoRhythm.HeartRateVariability(date)) - (8 * strain);

        var lowest = 47 + (5 * DemoRhythm.LowestHeartRate(date)) + (isAfterLongRun ? 1.5 : 0);

        var deep = Part(0.2 + (0.09 * DemoRhythm.DeepSleep(date)));
        var rem = Part(dice.Between(0.19, 0.25));
        var awake = Part(dice.Between(0.03, 0.07));
        return new DemoNight(
            Math.Round(variability), Math.Round(lowest), Math.Round(lowest + dice.Between(4, 7), 1),
            deep, length - deep - rem - awake, rem, awake, TimeSpan.FromMinutes(Math.Round(dice.Between(4, 18))));

        TimeSpan Part(double share) => TimeSpan.FromSeconds(Math.Round(length.TotalMinutes * share * 2) * 30);
    }

    /// <returns>A short nap after some of the long runs, otherwise null.</returns>
    public DemoSleep? GetNap()
    {
        if (Workout?.Kind != DemoWorkoutKind.LongRun || IsWorkoutLate || !DemoRhythm.HasNap(date))
        {
            return null;
        }

        var dice = new DemoDice(date, DemoPurpose.Nap);

        var start = At(new TimeOnly(15, 30).AddMinutes(Math.Round(dice.Between(0, 20))));
        return new DemoSleep(start, start.AddMinutes(Math.Round(dice.Between(20, 35))), IsNap: true);
    }

    /// <summary>One sample for every ten minutes of the day, which lasts 23 or 25 hours when the clocks change.</summary>
    public IReadOnlyList<DemoSample> GetSamples()
    {
        var dice = new DemoDice(date, DemoPurpose.Samples);
        var tomorrow = new DemoDay(date.AddDays(1), timeZone);
        DemoSleep[] sleeps = GetNap() is { } nap ? [GetNight(), nap, tomorrow.GetNight()] : [GetNight(), tomorrow.GetNight()];

        var end = tomorrow.At(TimeOnly.MinValue);
        var slots = new List<(DateTimeOffset Start, bool IsAsleep, WorkoutPart Workout, double Walking)>();
        for (var start = At(TimeOnly.MinValue); start < end; start += ActivitySample.Length)
        {
            var isAsleep = sleeps.Any(sleep => sleep.Covers(start));
            var workout = MeasureWorkout(start);
            var chance = dice.Next();
            var walking = isAsleep || chance < 0.2 ? 0 : WalkingAt(start) * (0.2 + (2 * chance * chance)) * (1 - workout.Share);
            slots.Add((start, isAsleep, workout, walking));
        }

        var stepsPerUnit = GetWalkingSteps() / slots.Sum(slot => slot.Walking);

        return slots.Select(slot =>
        {
            var steps = slot.Walking * stepsPerUnit;
            var noise = dice.Between(-1, 1);
            var atEase = slot.IsAsleep ? 52 + (2 * noise) : 66 + (4 * noise) + (steps * 0.04);
            return new DemoSample(
                slot.Start,
                (slot.IsAsleep ? 0.1 : (AwakeKilocaloriesPerSample + (0.6 * noise)) * (1 - slot.Workout.Share))
                    + (steps * KilocaloriesPerStep) + slot.Workout.Kilocalories,
                (int)Math.Round(steps + slot.Workout.Steps),
                (atEase * (1 - slot.Workout.Share)) + (slot.Workout.HeartRate * slot.Workout.Share),
                sleeps.FirstOrDefault(sleep => sleep.Covers(slot.Start))?.Night is { } night
                    ? Math.Round(night.HeartRateVariability + (9 * noise))
                    : null);
        }).ToList();
    }

    /// <summary>
    /// Meals follow both this day and the two weeks around it, so hard days end in a deficit and easy ones in a surplus.
    /// Over a longer time they follow the energy that was really used, which is less than the watch says, and the weight.
    /// </summary>
    public IReadOnlyList<DemoMeal> GetMeals()
    {
        var dice = new DemoDice(date, DemoPurpose.Appetite);
        var appetite = GetAppetite();
        var isLongRun = Workout?.Kind == DemoWorkoutKind.LongRun && !IsWorkoutLate;

        (string Key, DemoName Name, TimeOnly Time, double Share, DemoPortion[] Dish)[] plan =
        [
            ("breakfast", Breakfast, _isWeekend ? new(7, 45) : new(7, 5), 0.23, DemoMenu.On(date, DemoMenu.Breakfasts)),
            ("second_breakfast", SecondBreakfast, _isWeekend ? new(12, 0) : new(10, 30), isLongRun ? 0.19 : 0.12,
                isLongRun ? DemoMenu.LongRunFuel : DemoMenu.On(date, DemoMenu.SecondBreakfasts)),
            ("dinner", Dinner, _isWeekend ? new(14, 30) : new(13, 15), 0.30, DemoMenu.On(date, DemoMenu.Dinners)),
            ("snack", Snack, new(16, 20), 0.10, DemoMenu.On(date, DemoMenu.Snacks)),
            ("supper", Supper, IsWorkoutLate ? new(20, 40) : new(19, 40), 0.25, DemoMenu.On(date, DemoMenu.Suppers)),
        ];

        // Whatever one meal is short of, the next ones make up for.
        var meals = new List<DemoMeal>();
        var leftToEat = appetite;
        var leftShare = plan.Sum(meal => meal.Share);
        foreach (var (key, name, time, share, dish) in plan)
        {
            var items = Serve(dish, leftToEat * share / leftShare);
            meals.Add(new DemoMeal(key, name, time.AddMinutes(Math.Round(dice.Between(0, 15))), items));
            leftToEat -= items.Sum(item => item.Grams * item.Food.KilocaloriesPerGram);
            leftShare -= share;
        }

        return meals;
    }

    private static List<DemoMealItem> Serve(DemoPortion[] dish, double kilocalories)
    {
        var portions = dish.ToLookup(portion => portion.IsFlexible, portion => portion.Grams * portion.Food.KilocaloriesPerGram);
        var size = portions[true].Any()
            ? Math.Clamp((kilocalories - portions[false].Sum()) / portions[true].Sum(), 0.5, 1.8)
            : 1;

        return dish
            .Select(portion => new DemoMealItem(
                portion.Food,
                portion.IsFlexible ? Math.Round(portion.Grams * size / 5) * 5 : portion.Grams))
            .ToList();
    }

    private double GetAppetite()
    {
        var dice = new DemoDice(date, DemoPurpose.Hunger);
        var usual = Enumerable.Range(-7, 15).Average(days => new DemoDay(date.AddDays(days), timeZone).EstimateBurned());

        // Light days take away about as much as a proper meal after a long run adds.
        var habit = Workout?.Kind == DemoWorkoutKind.LongRun && DemoRhythm.IsRefuelled(date) ? 450
            : DemoRhythm.IsLightEatingDay(date) ? -430
            : 0;

        return (((0.5 * EstimateBurned()) + (0.5 * usual)) / DemoPerson.WatchOverstatement)
            + DemoPerson.SurplusOn(date) + habit + dice.Between(-180, 180);
    }

    /// <summary>How much less is eaten than the watch says was burned.</summary>
    private double GetDeficit() => EstimateBurned() - GetAppetite();

    private double EstimateBurned()
    {
        // Found by comparing the estimate with whole days as the app works them out.
        const double awakeSamples = 107;
        var resting = DemoPerson.RestingPerDay(date);
        var movement = (GetWalkingSteps() * KilocaloriesPerStep) + (awakeSamples * AwakeKilocaloriesPerSample);
        var workout = Workout is null ? 0 : Workout.Kilocalories - (resting * Workout.Duration.TotalDays);
        return resting + movement + workout;
    }

    /// <summary>Steps outside workouts. A long run or a hike leaves less appetite for walking.</summary>
    private double GetWalkingSteps()
    {
        var dice = new DemoDice(date, DemoPurpose.Steps);
        return Workout?.Kind switch
        {
            DemoWorkoutKind.LongRun or DemoWorkoutKind.Hike => dice.Between(3000, 5000),
            _ when _isWeekend => dice.Between(5500, 10500),
            _ => dice.Between(6000, 9500),
        };
    }

    /// <summary>How much walking a time of day usually holds, compared to other times.</summary>
    private double WalkingAt(DateTimeOffset moment)
    {
        var hour = TimeZoneInfo.ConvertTime(moment, timeZone).TimeOfDay.TotalHours;
        return (_isWeekend, hour) switch
        {
            (_, < 7.5 or >= 21.5) => 0.4,
            (true, >= 9 and < 19) => 1.2,
            (true, _) => 0.6,
            (false, < 8.5) => 2.6, // to work
            (false, >= 12 and < 13) => 1.8,
            (false, >= 16.5 and < 19) => 1.6,
            (false, >= 19) => 0.8,
            _ => 0.5, // at the desk
        };
    }

    /// <summary>The part of the workout that falls into the ten minutes from <paramref name="start"/>.</summary>
    private WorkoutPart MeasureWorkout(DateTimeOffset start)
    {
        if (Workout is null)
        {
            return default;
        }

        var workoutStart = At(Workout.Start);
        var minutes = Enumerable.Range(0, Workout.HeartRateByMinute.Count)
            .Where(minute => workoutStart.AddMinutes(minute) is var time && time >= start && time < start + ActivitySample.Length)
            .ToList();
        if (minutes.Count == 0)
        {
            return default;
        }

        // A higher heart rate means a larger share of the energy.
        var aboveRest = Workout.Kilocalories - (DemoPerson.RestingPerDay(date) * Workout.Duration.TotalDays);
        var allBeats = Workout.HeartRateByMinute.Sum(rate => rate - DemoPerson.RestingHeartRate);
        var beats = minutes.Sum(minute => Workout.HeartRateByMinute[minute] - DemoPerson.RestingHeartRate);

        return new WorkoutPart(
            aboveRest * WorkoutShareInSamples * beats / allBeats,
            Workout.StepsPerMinute * minutes.Count,
            minutes.Average(minute => Workout.HeartRateByMinute[minute]),
            minutes.Count / ActivitySample.Length.TotalMinutes);
    }

    /// <param name="Share">How much of the ten minutes the workout takes up, from 0 to 1.</param>
    private readonly record struct WorkoutPart(double Kilocalories, double Steps, double HeartRate, double Share);
}
