namespace BodyStack.Server.Application.Tracking;

public sealed record WeeklyTrackingEntry(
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
