namespace BodyStack.Server.Integrations.Demo;

internal enum DemoWorkoutKind
{
    EasyRun,
    TempoRun,
    HillRun,
    LongRun,
    Hike,
    Strength,
}

/// <summary>The training plan: which workout falls on a date, and what the watch measured during it.</summary>
/// <remarks>
/// A week has two or three weekday sessions, a long run and sometimes a hike. The long run grows for three weeks and
/// is short in the fourth. Energy follows from weight, distance and ascent, and heart rate follows from energy per
/// hour, so the numbers of one workout always fit together.
/// Some weekday sessions, and some long runs on hot days, start later than the others. Nothing else depends on that.
/// </remarks>
internal sealed record DemoWorkout(
    DemoWorkoutKind Kind,
    DateOnly Date,
    TimeOnly Start,
    TimeSpan Duration,
    double Kilometers,
    double AscentMeters,
    double DescentMeters,
    double Kilocalories,
    double StepsPerMinute,
    IReadOnlyList<double> HeartRateByMinute)
{
    /// <summary>Best effort for an hour, in beats per minute. The training stress score compares with it.</summary>
    private const double ThresholdHeartRate = 170;

    private static readonly double[] LongRunKilometers = [14, 17, 20, 12];

    public double AverageHeartRate => HeartRateByMinute.Average();

    /// <summary>An hour at the threshold counts as 100.</summary>
    public double TrainingStressScore
    {
        get
        {
            var intensity = (AverageHeartRate - DemoPerson.RestingHeartRate) / (ThresholdHeartRate - DemoPerson.RestingHeartRate);
            return Math.Round(100 * Duration.TotalHours * intensity * intensity, 1);
        }
    }

    /// <summary>In degrees Celsius, measured on the wrist. The gym is always equally warm.</summary>
    public double AverageTemperature => Kind == DemoWorkoutKind.Strength
        ? 22
        : Math.Round(12.5 + (10 * DemoRhythm.Season(Date, topDay: 200)) + (3 * DemoRhythm.LowestHeartRate(Date)), 1);

    /// <summary>The number Suunto uses for this kind of sport.</summary>
    public int SuuntoActivityId => Kind switch
    {
        DemoWorkoutKind.Hike => 11,
        DemoWorkoutKind.Strength => 23,
        DemoWorkoutKind.LongRun or DemoWorkoutKind.HillRun => 22,
        _ => 1,
    };

    /// <returns>Null on a rest day.</returns>
    public static DemoWorkout? On(DateOnly date)
    {
        var dice = new DemoDice(date, DemoPurpose.Workout);
        return KindOn(date, dice) is { } kind ? Create(kind, date, dice) : null;
    }

    private static DemoWorkoutKind? KindOn(DateOnly date, DemoDice dice)
    {
        var week = WeekOf(date);

        // Life gets in the way of a weekday session now and then.
        var skipped = dice.Chance(0.1);

        var longRunDay = week % 5 == 2 ? DayOfWeek.Sunday : DayOfWeek.Saturday;
        if (date.DayOfWeek == longRunDay)
        {
            return DemoWorkoutKind.LongRun;
        }

        return date.DayOfWeek switch
        {
            DayOfWeek.Tuesday when !skipped => DemoWorkoutKind.EasyRun,
            DayOfWeek.Wednesday when !skipped => DemoWorkoutKind.Strength,
            DayOfWeek.Thursday when !skipped => week % 2 == 0 ? DemoWorkoutKind.TempoRun : DemoWorkoutKind.HillRun,
            DayOfWeek.Sunday when week % 3 == 0 => DemoWorkoutKind.Hike,
            DayOfWeek.Sunday when week % 3 == 1 => DemoWorkoutKind.EasyRun,
            _ => null,
        };
    }

    private static DemoWorkout Create(DemoWorkoutKind kind, DateOnly date, DemoDice dice)
    {
        if (kind == DemoWorkoutKind.Strength)
        {
            var length = TimeSpan.FromSeconds(Math.Round(dice.Between(45, 60) * 60));
            return new DemoWorkout(
                kind, date, StartOf(kind, date, dice), length, 0, 0, 0,
                Math.Round(length.TotalHours * dice.Between(350, 400)),
                StepsPerMinute: 12,
                HeartRates(kind, date, length, dice.Between(106, 116)));
        }

        var (kilometers, ascentPerKilometer, secondsPerKilometer, stepsPerMinute) = kind switch
        {
            DemoWorkoutKind.EasyRun => (dice.Between(7, 9), dice.Between(4, 9), dice.Between(345, 362), 168),
            DemoWorkoutKind.TempoRun => (dice.Between(8.5, 10.5), dice.Between(3, 7), dice.Between(310, 324), 174),
            DemoWorkoutKind.HillRun => (dice.Between(7.5, 9), dice.Between(30, 42), dice.Between(355, 370), 163),
            DemoWorkoutKind.LongRun =>
                (LongRunKilometers[WeekOf(date) % 4] + dice.Between(-0.9, 0.9), dice.Between(26, 40), dice.Between(362, 382), 159),
            _ => (dice.Between(9, 13), dice.Between(32, 48), dice.Between(780, 850), 104.0),
        };

        var distance = Math.Round(kilometers, 2);
        var ascent = Math.Round(distance * ascentPerKilometer);
        var duration = TimeSpan.FromSeconds(Math.Round((distance * secondsPerKilometer) + (ascent * (kind == DemoWorkoutKind.Hike ? 4 : 2.4))));

        // Moving a kilogram over a kilometre takes about 1 kcal running and 0.8 walking. Climbing comes on top.
        var perKilogramKilometer = kind == DemoWorkoutKind.Hike ? 0.8 : 1.02;
        var kilocalories = Math.Round((distance * DemoPerson.Body.WeightKg * perKilogramKilometer) + (ascent * 0.6));

        return new DemoWorkout(
            kind, date, StartOf(kind, date, dice), duration, distance, ascent,
            DescentMeters: Math.Max(0, ascent + Math.Round(dice.Between(-8, 8))),
            kilocalories,
            stepsPerMinute + dice.Between(-2, 2),
            HeartRates(kind, date, duration, AverageHeartRateFor(kind, kilocalories / duration.TotalHours, date, dice)));
    }

    private static TimeOnly StartOf(DemoWorkoutKind kind, DateOnly date, DemoDice dice)
    {
        var isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        var earliest = kind == DemoWorkoutKind.Hike ? new TimeOnly(9, 50)
            : kind == DemoWorkoutKind.LongRun && DemoRhythm.IsLateLongRun(date) ? new TimeOnly(17, 45)
            : isWeekend ? new TimeOnly(8, 50)
            : DemoRhythm.IsLateSession(date) ? new TimeOnly(18, 40)
            : new TimeOnly(17, 20);
        return earliest.AddMinutes(Math.Round(dice.Between(0, 30)));
    }

    private static double AverageHeartRateFor(DemoWorkoutKind kind, double kilocaloriesPerHour, DateOnly date, DemoDice dice)
    {
        if (kind == DemoWorkoutKind.Hike)
        {
            return dice.Between(104, 114);
        }

        // While running, heart rate rises in step with the energy used.
        var effort = kilocaloriesPerHour * 24 / DemoPerson.RestingPerDay(date);
        var share = (effort - 1) / (DemoPerson.MaxEffort - 1);
        return DemoPerson.RestingHeartRate + ((DemoPerson.MaxHeartRate - DemoPerson.RestingHeartRate) * share) + dice.Between(-2, 2);
    }

    private static List<double> HeartRates(DemoWorkoutKind kind, DateOnly date, TimeSpan duration, double average)
    {
        var dice = new DemoDice(date, DemoPurpose.HeartRate);
        var minutes = (int)Math.Ceiling(duration.TotalMinutes);

        var shape = Enumerable.Range(0, minutes).Select(minute =>
        {
            var progress = (double)minute / minutes;
            var warmUp = minute < 8 ? -3.0 * (8 - minute) : 0;
            var effort = kind switch
            {
                DemoWorkoutKind.TempoRun => progress is > 0.25 and < 0.8 ? 12 : -8,
                DemoWorkoutKind.HillRun => 11 * Math.Sin(minute * Math.Tau / 9),
                DemoWorkoutKind.LongRun or DemoWorkoutKind.Hike => (12 * Math.Sin(minute * Math.Tau / 26)) + (6 * progress),
                DemoWorkoutKind.Strength => 14 * Math.Sin(minute * Math.Tau / 5),
                _ => 5 * progress,
            };
            return warmUp + effort + dice.Between(-2.5, 2.5);
        }).ToList();

        var shift = average - shape.Average();
        return shape.Select(value => value + shift).ToList();
    }

    /// <summary>Weeks start on Monday, like the first day of the calendar.</summary>
    private static int WeekOf(DateOnly date) => date.DayNumber / 7;
}
