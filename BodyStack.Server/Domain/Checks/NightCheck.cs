using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Statistics;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Checks;

public enum NightAnswer
{
    Difference,
    NoDifference,
    TooFewNights,
}

/// <summary>Why a night takes no part in a comparison.</summary>
public enum LeftOutReason
{
    /// <summary>The watch recorded no night.</summary>
    NoNight,

    /// <summary>There is a night, but not the value in question.</summary>
    NotMeasured,

    /// <summary>Nothing was entered in Fitatu on the day before.</summary>
    NoMeals,

    /// <summary>The meals of the day before have not been fetched yet.</summary>
    MealsPending,

    /// <summary>The watch recorded nothing on the day before, so nobody knows whether there was a workout or a nap.</summary>
    NoWatch,

    /// <summary>There was a workout on the day before, but the watch did not measure what the question is about.</summary>
    WorkoutNotMeasured,
}

/// <param name="After">Whether the day before was one the question is about.</param>
public readonly record struct ComparedNight(DateOnly Date, double Value, bool After);

/// <summary>Everything the comparison needs to know about a person's year.</summary>
/// <param name="Days">The days before the nights.</param>
/// <param name="Sleep">Nights and naps.</param>
/// <param name="Workouts">Also the base for what counts as a hard workout.</param>
public sealed record NightHistory(IReadOnlyList<Day> Days, IReadOnlyList<SleepRecord> Sleep, IReadOnlyList<WorkoutRecord> Workouts);

/// <summary>
/// Compares the nights after days of one kind with all other nights. It finds relations, and never says that one thing
/// causes the other. The method and its limits are described in docs/CHECKS.md.
/// </summary>
/// <param name="From">The first night that could take part.</param>
/// <param name="Comparison">Null when there are too few nights.</param>
/// <param name="HardWorkout">Set only when the question is about hard workouts, and there are any workouts.</param>
public sealed record NightCheck(
    NightQuestion Question,
    DateOnly From,
    DateOnly To,
    NightAnswer Answer,
    IReadOnlyList<ComparedNight> Nights,
    GroupComparison? Comparison,
    HardWorkout? HardWorkout,
    IReadOnlyDictionary<LeftOutReason, int> LeftOut)
{
    /// <summary>In each of the two groups.</summary>
    public const int NeededNights = 20;

    public const int DeficitKilocalories = 500;

    public const double LongRunMeters = 15_000;

    /// <summary>A workout is late when it ends after this time, on the clock where it took place.</summary>
    public static readonly TimeOnly LateAfter = new(19, 0);

    private static readonly HashSet<string> Runs = ["running", "trail_running", "treadmill"];

    /// <param name="today">Tonight has not come yet, so the last night is the one that ended today.</param>
    public static NightCheck Run(NightQuestion question, NightHistory history, DateOnly from, DateOnly today)
    {
        var nights = Night.From(history.Sleep);

        // Days before the first night say nothing: the person may not have had the watch yet. Last night may still be on it.
        from = nights.Count == 0 || nights.Keys.Min() < from ? from : nights.Keys.Min();
        var to = nights.ContainsKey(today) ? today : today.AddDays(-1);

        var hard = question.Cause == CheckCause.HardWorkout ? HardWorkout.From(history.Workouts) : null;
        var isAfter = CauseOf(question.Cause, history, hard);

        var compared = new List<ComparedNight>();
        var leftOut = new Dictionary<LeftOutReason, int>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var night = nights.GetValueOrDefault(date);
            var (after, unknown) = isAfter(date.AddDays(-1));
            if (night is null)
            {
                LeaveOut(LeftOutReason.NoNight);
            }
            else if (night.Get(question.Effect) is not { } value)
            {
                LeaveOut(LeftOutReason.NotMeasured);
            }
            else if (unknown is { } reason)
            {
                LeaveOut(reason);
            }
            else
            {
                compared.Add(new ComparedNight(date, value, after));
            }
        }

        var groups = compared.ToLookup(n => n.After, n => (n.Date, n.Value));
        var comparison = groups[true].Count() >= NeededNights && groups[false].Count() >= NeededNights
            ? GroupComparison.Of(groups[true].ToList(), groups[false].ToList(), NightQuestion.Confidence)
            : null;
        var answer = comparison is null ? NightAnswer.TooFewNights
            : comparison.IsVisible ? NightAnswer.Difference
            : NightAnswer.NoDifference;

        return new NightCheck(question, from, to, answer, compared, comparison, hard, leftOut);

        void LeaveOut(LeftOutReason reason) => leftOut[reason] = leftOut.GetValueOrDefault(reason) + 1;
    }

    /// <summary>Tells for a day whether it is one the question is about, or why that is not known.</summary>
    private static Func<DateOnly, (bool After, LeftOutReason? Unknown)> CauseOf(CheckCause cause, NightHistory history, HardWorkout? hard)
    {
        var days = history.Days.ToDictionary(d => d.Date);
        if (cause == CheckCause.Deficit)
        {
            return date => days.GetValueOrDefault(date) switch
            {
                { Balance: { } balance } => (balance < -DeficitKilocalories, null),
                { MealsPending: true } => (false, LeftOutReason.MealsPending),
                { Eaten: null } => (false, LeftOutReason.NoMeals),
                _ => (false, LeftOutReason.NoWatch),
            };
        }

        var napDays = history.Sleep.Where(s => s.IsNap).Select(s => s.Date).ToHashSet();
        var workouts = history.Workouts.ToLookup(w => w.Date);
        return date => days.GetValueOrDefault(date)?.Burned is null ? (false, LeftOutReason.NoWatch) : cause switch
        {
            CheckCause.Nap => (napDays.Contains(date), null),
            CheckCause.LateWorkout => (workouts[date].Any(IsLate), null),
            CheckCause.LongRun => AnyOf(workouts[date].Where(w => Runs.Contains(w.Type)), run => run.DistanceMeters is { } m ? m >= LongRunMeters : null),
            CheckCause.HardWorkout => AnyOf(workouts[date], workout => hard?.Includes(workout)),
            _ => throw new ArgumentOutOfRangeException(nameof(cause)),
        };
    }

    private static (bool After, LeftOutReason? Unknown) AnyOf(IEnumerable<WorkoutRecord> workouts, Func<WorkoutRecord, bool?> matches)
    {
        var results = workouts.Select(matches).ToList();
        return results.Contains(true) ? (true, null)
            : results.Contains(null) ? (false, LeftOutReason.WorkoutNotMeasured)
            : (false, null);
    }

    /// <summary>A workout that goes on past midnight ends the next day, and is late as well.</summary>
    private static bool IsLate(WorkoutRecord workout)
        => workout.LocalEnd > DateOnly.FromDateTime(workout.LocalStart).ToDateTime(LateAfter);
}
