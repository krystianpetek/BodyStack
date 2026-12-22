namespace BodyStack.Server.Application.Tracking;

public sealed record DailyTrackingEntry(
    string Date,
    int? Steps,
    decimal? Calories,
    double? Burned,
    double? SleepHours,
    decimal? Bodyweight,
    string? Note);