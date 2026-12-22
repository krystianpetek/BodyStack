namespace BodyStack.Server.Api.Tracking;

public sealed record DailyTrackingResponse(
    string Date,
    int? Steps,
    decimal? Calories,
    double? Burned,
    double? SleepHours,
    decimal? Bodyweight,
    string? Note);