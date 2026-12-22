using BodyStack.Server.Application.Fitatu;
using BodyStack.Server.Application.Suunto;
using BodyStack.Server.Domain.Services;

namespace BodyStack.Server.Application.Tracking;

public sealed class GenerateDailyTrackingExportUseCase
{
    private readonly SuuntoGetDailyActivitySummaryUseCase _activityUseCase;
    private readonly SuuntoGetDailySleepSummaryUseCase _sleepUseCase;
    private readonly SuuntoGetUserProfileUseCase _userProfileUseCase;
    private readonly BmrCalculator _bmrCalculator;
    private readonly IFitatuSessionRepository _fitatuSessions;
    private readonly IMonthDaySummaryRepository _monthDaySummaryRepository;
    private readonly ILogger<GenerateDailyTrackingExportUseCase> _logger;

    public GenerateDailyTrackingExportUseCase(
        SuuntoGetDailyActivitySummaryUseCase activityUseCase,
        SuuntoGetDailySleepSummaryUseCase sleepUseCase,
        SuuntoGetUserProfileUseCase userProfileUseCase,
        BmrCalculator bmrCalculator,
        IFitatuSessionRepository fitatuSessions,
        IMonthDaySummaryRepository monthDaySummaryRepository,
        ILogger<GenerateDailyTrackingExportUseCase> logger)
    {
        _activityUseCase = activityUseCase;
        _sleepUseCase = sleepUseCase;
        _userProfileUseCase = userProfileUseCase;
        _bmrCalculator = bmrCalculator;
        _fitatuSessions = fitatuSessions;
        _monthDaySummaryRepository = monthDaySummaryRepository;
        _logger = logger;
    }

    public async Task<IReadOnlyList<DailyTrackingEntry>> ExecuteAsync(
        string sttAuthorization,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        var ttl = TimeSpan.FromMinutes(15);

        var activityTask = _activityUseCase.ExecuteAsync(sttAuthorization, ttl, from, to, cancellationToken);
        var sleepTask = _sleepUseCase.ExecuteAsync(sttAuthorization, ttl, from, to, cancellationToken);
        var profileTask = _userProfileUseCase.ExecuteAsync(sttAuthorization, cancellationToken);

        var fitatuDataTask = GetFitatuDataAsync(from, to, cancellationToken);

        var profile = await profileTask;
        var bmrPerDay = _bmrCalculator.CalculateBmr(profile.WeightKg, profile.HeightCm, profile.Age, profile.Gender);

        var activityDays = await activityTask;
        var sleepDays = await sleepTask;
        var fitatuData = await fitatuDataTask;

        var activityMap = activityDays.ToDictionary(a => a.Date);
        var sleepMap = sleepDays.ToDictionary(s => s.Date);

        var entries = new List<DailyTrackingEntry>();
        var missingFitatuDays = 0;

        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var dateStr = date.ToString("yyyy-MM-dd");

            int? steps = null;
            if (activityMap.TryGetValue(dateStr, out var activity))
            {
                steps = activity.Steps;
            }

            double activityEnergy = activityMap.TryGetValue(dateStr, out var act) ? act.EnergyConsumption : 0;
            double? burned = bmrPerDay + activityEnergy;

            double? sleepHours = null;
            if (sleepMap.TryGetValue(dateStr, out var sleep))
            {
                sleepHours = sleep.TotalSleepSeconds / 3600.0;
            }

            decimal? calories = null;
            if (fitatuData.TryGetValue(dateStr, out var daySummary) && daySummary.Status == MonthDaySummaryStatus.Ready)
            {
                calories = daySummary.Energy;
            }
            else
            {
                missingFitatuDays++;
            }

            entries.Add(new DailyTrackingEntry(
                Date: dateStr,
                Steps: steps,
                Calories: calories,
                Burned: burned,
                SleepHours: sleepHours,
                Bodyweight: null,
                Note: null));
        }

        if (missingFitatuDays > 0)
        {
            _logger.LogWarning("Fitatu calories missing for {Count} days in range {From}-{To}", missingFitatuDays, from.ToString("yyyy-MM-dd"), to.ToString("yyyy-MM-dd"));
        }

        return entries;
    }

    private async Task<Dictionary<string, MonthDaySummaryDto>> GetFitatuDataAsync(
        DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var session = await _fitatuSessions.GetLatestAsync(cancellationToken);
        if (session is null)
        {
            _logger.LogWarning("No Fitatu session found, calories will be empty");
            return [];
        }

        var result = new Dictionary<string, MonthDaySummaryDto>();
        var currentMonth = new DateOnly(from.Year, from.Month, 1);

        while (currentMonth <= to)
        {
            var yearMonth = currentMonth.ToString("yyyy-MM");
            try
            {
                var summaries = await _monthDaySummaryRepository.GetByYearMonthAsync(session.FitatuUserId, yearMonth, cancellationToken);
                foreach (var s in summaries)
                {
                    result[s.Date] = s;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to get Fitatu month data for {YearMonth}", yearMonth);
            }

            currentMonth = currentMonth.Month == 12
                ? new DateOnly(currentMonth.Year + 1, 1, 1)
                : new DateOnly(currentMonth.Year, currentMonth.Month + 1, 1);
        }

        return result;
    }
}