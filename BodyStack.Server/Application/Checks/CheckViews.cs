using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Checks;

namespace BodyStack.Server.Application.Checks;

/// <summary>An answer about nights, as the client gets it. The unit of every value follows from the effect.</summary>
/// <param name="Questions">How many questions there are, which decides how sure each answer has to be.</param>
/// <param name="Difference">The average of the nights after minus the average of the others.</param>
/// <param name="Margin">How large a difference chance alone could make. Null when there are too few nights.</param>
public sealed record NightCheckView(
    CheckCause Cause,
    CheckEffect Effect,
    DateOnly From,
    DateOnly To,
    NightAnswer Answer,
    int NeededNights,
    int Questions,
    NightCheckView.Group After,
    NightCheckView.Group Others,
    double? Difference,
    double? Margin,
    NightCheckView.Hard? HardWorkout,
    IReadOnlyList<NightCheckView.Left> LeftOut,
    IReadOnlyList<ComparedNight> Nights,
    UpdatesView Updates)
{
    public sealed record Group(int Nights, double? Average);

    public sealed record Hard(LoadMeasure Measure, double AtLeast, int Workouts);

    public sealed record Left(LeftOutReason Reason, int Nights);

    public static NightCheckView Create(NightCheck check, UpdatesView updates) => new(
        check.Question.Cause,
        check.Question.Effect,
        check.From,
        check.To,
        check.Answer,
        NightCheck.NeededNights,
        NightQuestion.Count,
        GroupOf(check, after: true),
        GroupOf(check, after: false),
        Round(check.Comparison?.Difference),
        Round(check.Comparison?.Margin),
        check.HardWorkout is { } hard ? new Hard(hard.Measure, Math.Round(hard.AtLeast, 1), hard.Workouts) : null,
        check.LeftOut.OrderBy(left => left.Key).Select(left => new Left(left.Key, left.Value)).ToList(),
        check.Nights.Select(night => night with { Value = Math.Round(night.Value, 2) }).ToList(),
        updates);

    private static Group GroupOf(NightCheck check, bool after)
    {
        var values = check.Nights.Where(night => night.After == after).Select(night => night.Value).ToList();
        return new Group(values.Count, values.Count == 0 ? null : Round(values.Average()));
    }

    private static double? Round(double? value) => value is { } known ? Math.Round(known, 2) : null;
}

/// <summary>An answer about the watch, as the client gets it. Energy is in kcal a day, weights are in kilograms.</summary>
/// <param name="Excess">How much more the watch shows, as a share: 0.06 is 6% too much. Set together with the other estimates.</param>
/// <param name="ReliableWeeks">No shorter period gets a result.</param>
/// <param name="Intervals">Where the weights may come from.</param>
public sealed record WatchCheckView(
    int Weeks,
    IReadOnlyList<int> Periods,
    int ReliableWeeks,
    DateOnly From,
    DateOnly To,
    WatchAnswer Answer,
    int Days,
    int CompleteDays,
    int NeededDays,
    int NeededWeights,
    double? WatchKcal,
    double? BodyKcal,
    double? BodyMargin,
    double? Excess,
    double? ExcessMargin,
    double? TrendStart,
    double? TrendEnd,
    IReadOnlyList<WatchCheckView.Weight> Weights,
    IReadOnlyList<WatchCheckView.Point> Line,
    WatchCheckView.WeightConnection Intervals,
    UpdatesView Updates)
{
    public sealed record Weight(DateOnly Date, double Kg);

    /// <param name="IsKnown">False when the day before had no balance, so the line goes on as on an average day.</param>
    public sealed record Point(DateOnly Date, double ByWatch, double? ByCorrectedWatch, bool IsKnown);

    public sealed record WeightConnection(ConnectionStatus Status, DateTimeOffset? FetchedAt);

    public static WatchCheckView Create(WatchCheck check, WeightConnection intervals, UpdatesView updates) => new(
        check.Weeks,
        WatchCheck.Periods,
        WatchCheck.ReliableWeeks,
        check.From,
        check.To,
        check.Answer,
        check.Days,
        check.CompleteDays,
        check.NeededDays,
        check.NeededWeights,
        Round(check.Estimate?.Watch, 0),
        Round(check.Estimate?.Body, 0),
        Round(check.Estimate?.BodyMargin, 0),
        Round(check.Estimate?.Excess, 4),
        Round(check.Estimate?.ExcessMargin, 4),
        Round(check.TrendStart, 3),
        Round(check.TrendEnd, 3),
        check.Weights.Select(w => new Weight(w.Date, w.Kilograms)).ToList(),
        check.Line.Select(p => new Point(p.Date, Math.Round(p.ByWatch, 3), Round(p.ByCorrectedWatch, 3), p.IsKnown)).ToList(),
        intervals,
        updates);

    private static double? Round(double? value, int decimals) => value is { } known ? Math.Round(known, decimals) : null;
}
