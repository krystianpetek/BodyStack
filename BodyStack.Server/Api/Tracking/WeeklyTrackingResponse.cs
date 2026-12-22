namespace BodyStack.Server.Api.Tracking;

public sealed record WeeklyTrackingResponse(
    string WeekStart,
    string WeekEnd,
    int IsoYear,
    int IsoWeek,
    int DaysWithData,
    int? TotalSteps,
    double? AvgSteps,
    decimal? TotalCaloriesEaten,
    decimal? AvgCaloriesEaten,
    double? TotalCaloriesBurned,
    double? AvgCaloriesBurned,
    double? TotalSleepHours,
    double? AvgSleepHours);
