using BodyStack.Server.Domain.Checks;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;
using Xunit;

namespace BodyStack.Server.Tests.Domain.Checks;

public sealed class NightCheckTests
{
    private static readonly DateOnly From = new(2026, 1, 1);
    private static readonly DateOnly Today = new(2026, 6, 30);

    private readonly List<Day> _days = [];
    private readonly List<SleepRecord> _sleep = [];
    private readonly List<WorkoutRecord> _workouts = [];

    public NightCheckTests()
    {
        for (var date = From.AddDays(-1); date < Today; date = date.AddDays(1))
        {
            _days.Add(NewDay(date, -100));
        }
    }

    [Fact]
    public void Nights_after_a_deficit_are_compared_with_all_others()
    {
        AddNights(date => date.DayNumber % 4 == 0 ? 50 : 60);
        SetBalance(date => date.DayNumber % 4 == 3 ? -501 : -500);

        var check = Run(CheckCause.Deficit, CheckEffect.Hrv);

        Assert.Equal(NightAnswer.Difference, check.Answer);
        Assert.Equal(-10, check.Comparison!.Difference, 0);
        Assert.InRange(check.Comparison.Margin, 0, 2);
        Assert.Equal(check.Nights.Count, Today.DayNumber - From.DayNumber + 1);
        Assert.All(check.Nights, night => Assert.Equal(night.Date.DayNumber % 4 == 0, night.After));
        Assert.Empty(check.LeftOut);
    }

    [Fact]
    public void Without_a_relation_no_difference_is_visible()
    {
        AddNights(_ => 60);
        SetBalance(date => date.DayNumber % 3 == 0 ? -900 : 0);

        Assert.Equal(NightAnswer.NoDifference, Run(CheckCause.Deficit, CheckEffect.Hrv).Answer);
    }

    [Theory]
    [InlineData(19, NightAnswer.TooFewNights)]
    [InlineData(20, NightAnswer.Difference)]
    public void Twenty_nights_are_needed_in_each_group(int count, NightAnswer expected)
    {
        AddNights(date => date.DayNumber - From.DayNumber < count ? 40 : 60);
        SetBalance(date => date.DayNumber - From.DayNumber < count - 1 ? -900 : 0);
        Assert.Equal(expected, Run(CheckCause.Deficit, CheckEffect.Hrv).Answer);

        SetBalance(date => date.DayNumber - From.DayNumber < count - 1 ? 0 : -900);
        Assert.Equal(expected, Run(CheckCause.Deficit, CheckEffect.Hrv).Answer);
    }

    [Fact]
    public void Nights_that_cannot_be_judged_are_left_out_and_counted()
    {
        AddNights(_ => 60);
        _days[10] = _days[10] with { Eaten = null, State = DayState.Incomplete };
        _days[11] = new Day(_days[11].Date, DayState.Incomplete, null, _days[11].Burned, MealsPending: true, WatchPending: false);
        _days[12] = _days[12] with { Burned = null, State = DayState.Incomplete };
        _sleep.RemoveAll(s => s.Date == From.AddDays(20) || s.Date == From.AddDays(21));
        var unmeasured = _sleep.FindIndex(s => s.Date == From.AddDays(30));
        _sleep[unmeasured] = NewNight(From.AddDays(30), null);

        var check = Run(CheckCause.Deficit, CheckEffect.Hrv);

        Assert.Equal(
            new Dictionary<LeftOutReason, int>
            {
                [LeftOutReason.NoNight] = 2,
                [LeftOutReason.NotMeasured] = 1,
                [LeftOutReason.NoMeals] = 1,
                [LeftOutReason.MealsPending] = 1,
                [LeftOutReason.NoWatch] = 1,
            },
            check.LeftOut);
        Assert.Equal(181, check.Nights.Count + check.LeftOut.Values.Sum());

        // Meals do not matter for a question about naps.
        Assert.Equal(
            [LeftOutReason.NoNight, LeftOutReason.NotMeasured, LeftOutReason.NoWatch],
            Run(CheckCause.Nap, CheckEffect.Hrv).LeftOut.Keys.Order());
    }

    [Fact]
    public void Time_before_the_first_night_and_the_night_still_to_come_do_not_count_as_gaps()
    {
        AddNights(_ => 60);
        _sleep.RemoveAll(s => s.Date < From.AddDays(100) || s.Date == Today);

        var check = Run(CheckCause.Deficit, CheckEffect.Hrv);

        Assert.Equal((From.AddDays(100), Today.AddDays(-1)), (check.From, check.To));
        Assert.Empty(check.LeftOut);
    }

    [Theory]
    [InlineData("2026-03-10 18:00", 60, false)]
    [InlineData("2026-03-10 18:01", 60, true)]
    [InlineData("2026-03-10 23:30", 60, true)] // ends the next day at 0:30
    [InlineData("2026-03-10 00:10", 60, false)]
    public void A_workout_is_late_when_it_ends_after_seven_on_its_own_clock(string start, int minutes, bool isLate)
    {
        AddNights(_ => 60);
        _workouts.Add(NewWorkout(DateTime.Parse(start), minutes: minutes));

        Assert.Equal(isLate, IsAfter(CheckCause.LateWorkout, new(2026, 3, 11)));
    }

    [Fact]
    public void A_long_run_has_to_be_a_run_with_a_known_distance()
    {
        AddNights(_ => 60);
        _workouts.Add(NewWorkout(new(2026, 3, 10, 9, 0, 0), distance: 15_000));
        _workouts.Add(NewWorkout(new(2026, 3, 12, 9, 0, 0), distance: 14_990));
        _workouts.Add(NewWorkout(new(2026, 3, 14, 9, 0, 0), distance: 60_000, type: "cycling"));
        _workouts.Add(NewWorkout(new(2026, 3, 16, 9, 0, 0), distance: null));

        Assert.True(IsAfter(CheckCause.LongRun, new(2026, 3, 11)));
        Assert.False(IsAfter(CheckCause.LongRun, new(2026, 3, 13)));
        Assert.False(IsAfter(CheckCause.LongRun, new(2026, 3, 15)));
        Assert.Equal(1, Run(CheckCause.LongRun, CheckEffect.Hrv).LeftOut[LeftOutReason.WorkoutNotMeasured]);
    }

    [Fact]
    public void A_nap_counts_on_its_own_day_and_is_never_a_night()
    {
        AddNights(_ => 60);
        _sleep.Add(NewNight(new(2026, 3, 10), null, isNap: true));

        Assert.True(IsAfter(CheckCause.Nap, new(2026, 3, 11)));
        Assert.False(IsAfter(CheckCause.Nap, new(2026, 3, 10)));
    }

    [Fact]
    public void Hard_is_what_the_hardest_quarter_of_ones_own_workouts_reach()
    {
        var workouts = Enumerable.Range(1, 40).Select(i => NewWorkout(new DateTime(2026, 2, 1).AddDays(i), stress: i)).ToList();

        var hard = HardWorkout.From(workouts)!;

        Assert.Equal((LoadMeasure.TrainingStressScore, 31, 40), (hard.Measure, hard.AtLeast, hard.Workouts));
        Assert.Equal(10, workouts.Count(w => hard.Includes(w) == true));
        Assert.Null(hard.Includes(NewWorkout(new(2026, 3, 1), stress: null)));
        Assert.Null(HardWorkout.From([]));
    }

    [Fact]
    public void Energy_tells_hard_from_easy_when_most_workouts_have_no_stress_score()
    {
        var workouts = Enumerable.Range(1, 8).Select(i => NewWorkout(new(2026, 2, i), stress: i == 1 ? 50 : null, kilocalories: 100 * i));

        Assert.Equal((LoadMeasure.Kilocalories, 700), (HardWorkout.From(workouts.ToList())!.Measure, HardWorkout.From(workouts.ToList())!.AtLeast));
    }

    [Fact]
    public void A_night_in_two_parts_is_one_night()
    {
        var date = new DateOnly(2026, 3, 1);
        var nights = Night.From([
            NewNight(date, 60, seconds: 3 * 3600, lowest: 50, deep: 3600),
            NewNight(date, 40, seconds: 1 * 3600, lowest: 45, deep: 1200),
            NewNight(date.AddDays(1), 60, seconds: 3600, lowest: 50, deep: 60),
            NewNight(date.AddDays(1), null, seconds: 3600, lowest: 48, deep: null)]);

        Assert.Equal(new Night(date, 55, 45, 80, 240), nights[date]);
        Assert.Equal(new Night(date.AddDays(1), null, 48, null, 120), nights[date.AddDays(1)]);
    }

    [Fact]
    public void All_questions_together_have_a_five_percent_chance_of_one_false_yes()
    {
        Assert.Equal(20, NightQuestion.Count);
        Assert.Equal(0.05, (1 - NightQuestion.Confidence) * NightQuestion.Count, 10);
    }

    private NightCheck Run(CheckCause cause, CheckEffect effect)
        => NightCheck.Run(new(cause, effect), new(_days, _sleep, _workouts), From, Today);

    private bool IsAfter(CheckCause cause, DateOnly night) => Run(cause, CheckEffect.Hrv).Nights.Single(n => n.Date == night).After;

    private void AddNights(Func<DateOnly, double> hrv)
    {
        for (var date = From; date <= Today; date = date.AddDays(1))
        {
            // A little of an even wobble, so that no group is without any spread.
            _sleep.Add(NewNight(date, hrv(date) + (date.DayNumber * 0.618 % 1)));
        }
    }

    private void SetBalance(Func<DateOnly, int> balance)
    {
        for (var i = 0; i < _days.Count; i++)
        {
            _days[i] = NewDay(_days[i].Date, balance(_days[i].Date));
        }
    }

    private static Day NewDay(DateOnly date, int balance)
    {
        var period = new TimeRange(new(date, default, TimeSpan.Zero), new(date.AddDays(1), default, TimeSpan.Zero));
        var burned = new Burned(0, 0, 2500, [], period, new(2500, TimeSpan.FromDays(1)), []);
        var eaten = new Eaten(new(2500 + balance, 0, 0, 0, 0, 0, 0), [new("dinner", "", [new("", 2500 + balance)])]);
        return new Day(date, DayState.Complete, eaten, burned, MealsPending: false, WatchPending: false);
    }

    private static SleepRecord NewNight(
        DateOnly date, double? hrv, bool isNap = false, int seconds = 28000, double? lowest = 47, int? deep = 6000) => new()
    {
        Date = date,
        IsNap = isNap,
        DurationSeconds = seconds,
        AverageHrv = hrv,
        LowestHeartRate = lowest,
        DeepSeconds = deep,
    };

    private static WorkoutRecord NewWorkout(
        DateTime start, int minutes = 60, double? distance = null, string type = "running", double? stress = 50, double? kilocalories = 500) => new()
    {
        Id = $"{start:s}",
        Type = type,
        Date = DateOnly.FromDateTime(start),
        LocalStart = start,
        LocalEnd = start.AddMinutes(minutes),
        DistanceMeters = distance,
        TrainingStressScore = stress,
        Kilocalories = kilocalories,
    };
}
