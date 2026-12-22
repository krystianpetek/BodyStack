using BodyStack.Server.Application.Fitatu;
using BodyStack.Server.Application.Telegram;
using BodyStack.Server.Security;

namespace BodyStack.Server.Infrastructure.Background;

public sealed class DailyReportScheduler : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DailyReportScheduler> _logger;

    private static readonly TimeSpan ReportTimeUtc = TimeSpan.Parse("12:40:00");
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

    public DailyReportScheduler(
        IServiceScopeFactory scopeFactory,
        ILogger<DailyReportScheduler> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Daily report scheduler started. Will send reports at {Time} UTC", ReportTimeUtc);

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTimeOffset.UtcNow;

            if (IsReportTime(now))
            {
                var today = DateOnly.FromDateTime(now.UtcDateTime);
                await SendDailyReportsAsync(today, stoppingToken);
            }

            await Task.Delay(CheckInterval, stoppingToken);
        }
    }

    private static bool IsReportTime(DateTimeOffset now)
    {
        var currentTime = now.TimeOfDay;
        return currentTime >= ReportTimeUtc && currentTime < ReportTimeUtc + CheckInterval;
    }

    private async Task SendDailyReportsAsync(DateOnly reportDate, CancellationToken stoppingToken)
    {
        _logger.LogInformation("Starting to send daily reports for date {Date}", reportDate);

        try
        {
            using var scope = _scopeFactory.CreateScope();

            var settingsRepo = scope.ServiceProvider.GetRequiredService<ITelegramSettingsRepository>();
            var useCase = scope.ServiceProvider.GetRequiredService<GenerateDailyReportUseCase>();
            var fitatuSessions = scope.ServiceProvider.GetRequiredService<IFitatuSessionRepository>();

            var enabledSettings = await settingsRepo.GetAllEnabledAsync(stoppingToken);
            _logger.LogInformation("Found {Count} users with enabled notifications", enabledSettings.Count);

            foreach (var settings in enabledSettings)
            {
                if (stoppingToken.IsCancellationRequested)
                    break;

                try
                {
                    var session = await fitatuSessions.GetLatestAsync(stoppingToken);
                    if (session is null)
                    {
                        _logger.LogWarning("No Fitatu session found for user {UserId}, skipping report", settings.UserId);
                        continue;
                    }

                    await useCase.ExecuteForUserAsync(
                        settings.UserId,
                        settings.ChatId,
                        session.Token,
                        reportDate,
                        stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send report to user {UserId}", settings.UserId);
                }
            }

            _logger.LogInformation("Finished sending daily reports for date {Date}", reportDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during daily report sending");
        }
    }
}
