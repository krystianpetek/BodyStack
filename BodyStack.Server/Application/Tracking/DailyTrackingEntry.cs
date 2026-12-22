namespace BodyStack.Server.Application.Tracking;

/// <param name="IsComplete">False for incomplete days and the current day, which are left out of calorie averages.</param>
/// <param name="IsCurrent">True for today, which is unfinished and left out of every average.</param>
public sealed record DailyTrackingEntry(
    string Date,
    int? Steps,
    decimal? Calories,
    double? Burned,
    double? SleepHours,
    decimal? Bodyweight,
    string? Note,
    bool IsComplete = true,
    bool IsCurrent = false);
