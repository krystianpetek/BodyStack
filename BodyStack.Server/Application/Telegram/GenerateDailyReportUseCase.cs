using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using BodyStack.Server.Application.Fitatu;
using BodyStack.Server.Application.Suunto;
using BodyStack.Server.Domain.Fitatu;
using BodyStack.Server.Integrations.Fitatu;

namespace BodyStack.Server.Application.Telegram;

public sealed class GenerateDailyReportUseCase
{
    private readonly IFitatuSessionRepository _fitatuSessions;
    private readonly IFitatuClient _fitatuClient;
    private readonly FitatuDayPlanTotalsCalculator _fitatuCalculator;
    private readonly SuuntoGetWorkoutsUseCase _suuntoWorkoutsUseCase;
    private readonly SuuntoGetDailySleepSummaryUseCase _suuntoSleepUseCase;
    private readonly SuuntoGetDailyActivitySummaryUseCase _suuntoActivityUseCase;
    private readonly ITelegramMessagingClient _telegramBotClient;
    private readonly ILogger<GenerateDailyReportUseCase> _logger;

    public GenerateDailyReportUseCase(
        IFitatuSessionRepository fitatuSessions,
        IFitatuClient fitatuClient,
        FitatuDayPlanTotalsCalculator fitatuCalculator,
        SuuntoGetWorkoutsUseCase suuntoWorkoutsUseCase,
        SuuntoGetDailySleepSummaryUseCase suuntoSleepUseCase,
        SuuntoGetDailyActivitySummaryUseCase suuntoActivityUseCase,
        ITelegramMessagingClient telegramBotClient,
        ILogger<GenerateDailyReportUseCase> logger)
    {
        _fitatuSessions = fitatuSessions;
        _fitatuClient = fitatuClient;
        _fitatuCalculator = fitatuCalculator;
        _suuntoWorkoutsUseCase = suuntoWorkoutsUseCase;
        _suuntoSleepUseCase = suuntoSleepUseCase;
        _suuntoActivityUseCase = suuntoActivityUseCase;
        _telegramBotClient = telegramBotClient;
        _logger = logger;
    }

    public async Task ExecuteForUserAsync(
        string userId,
        string chatId,
        string sttAuthorization,
        DateOnly reportDate,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Generating daily report for user {UserId} for date {Date}", userId, reportDate);

        var previousDay = reportDate.AddDays(-1);

        var burnedCalories = await GetBurnedCaloriesAsync(sttAuthorization, previousDay, cancellationToken);
        var eatenCalories = await GetEatenCaloriesAsync(previousDay, cancellationToken);
        var nightSleep = await GetNightSleepAsync(sttAuthorization, previousDay, cancellationToken);
        var steps = await GetStepsAsync(sttAuthorization, previousDay, cancellationToken);

        var message = FormatReport(previousDay, burnedCalories, eatenCalories, nightSleep, steps);

        try
        {
            await _telegramBotClient.SendMessageWithMarkdownAsync(chatId, message, cancellationToken);
            _logger.LogInformation("Daily report sent to user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send daily report to user {UserId}", userId);
            throw;
        }
    }

    private async Task<double> GetBurnedCaloriesAsync(string sttAuthorization, DateOnly date, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _suuntoWorkoutsUseCase.ExecuteAsync(
                sttAuthorization,
                TimeSpan.FromHours(1),
                date,
                date,
                cancellationToken);

            return result.TotalCalories;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get burned calories from Suunto");
            return 0;
        }
    }

    private async Task<double?> GetEatenCaloriesAsync(DateOnly date, CancellationToken cancellationToken)
    {
        try
        {
            var session = await _fitatuSessions.GetLatestAsync(cancellationToken);
            if (session is null)
            {
                _logger.LogWarning("No Fitatu session found");
                return null;
            }

            var json = await _fitatuClient.GetDietAndActivityPlanDayAsync(session.FitatuUserId, date, session.Token, cancellationToken)
                .FirstAsync()
                .ToTask(cancellationToken);

            var computed = _fitatuCalculator.Compute(json);
            return (double)computed.Totals.Energy;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get eaten calories from Fitatu");
            return null;
        }
    }

    private async Task<double> GetNightSleepAsync(string sttAuthorization, DateOnly date, CancellationToken cancellationToken)
    {
        try
        {
            var summaries = await _suuntoSleepUseCase.ExecuteAsync(
                sttAuthorization,
                TimeSpan.FromHours(1),
                date,
                date,
                cancellationToken);

            var daySummary = summaries.FirstOrDefault(s => s.Date == date.ToString("yyyy-MM-dd"));
            return daySummary?.NightSleepSeconds ?? 0;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get sleep data from Suunto");
            return 0;
        }
    }

    private async Task<int> GetStepsAsync(string sttAuthorization, DateOnly date, CancellationToken cancellationToken)
    {
        try
        {
            var summaries = await _suuntoActivityUseCase.ExecuteAsync(
                sttAuthorization,
                TimeSpan.FromHours(1),
                date,
                date,
                cancellationToken);

            var daySummary = summaries.FirstOrDefault(s => s.Date == date.ToString("yyyy-MM-dd"));
            return daySummary?.Steps ?? 0;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get steps from Suunto");
            return 0;
        }
    }

    private static string FormatReport(DateOnly date, double burnedCalories, double? eatenCalories, double nightSleepSeconds, int steps)
    {
        var dateStr = date.ToString("yyyy-MM-dd");
        
        var burnedStr = burnedCalories > 0 ? $"{burnedCalories:F0} kcal" : "brak danych";
        var eatenStr = eatenCalories.HasValue ? $"{eatenCalories:F0} kcal" : "brak danych";
        
        var sleepHours = (int)(nightSleepSeconds / 3600);
        var sleepMinutes = (int)((nightSleepSeconds % 3600) / 60);
        var sleepStr = nightSleepSeconds > 0 ? $"{sleepHours}h {sleepMinutes}min" : "brak danych";
        
        var stepsStr = steps > 0 ? $"{steps:N0}" : "brak danych";

        return $"""
            📊 *Raport dzienny - {dateStr}*

            🔥 Spalone kalorie: {burnedStr}
            🍽️ Zjedzone kalorie: {eatenStr}
            😴 Sen nocny: {sleepStr}
            👣 Kroki: {stepsStr}
            """;
    }
}
