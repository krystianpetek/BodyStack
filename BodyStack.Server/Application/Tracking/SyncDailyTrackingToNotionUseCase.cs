namespace BodyStack.Server.Application.Tracking;

public sealed class SyncDailyTrackingToNotionUseCase
{
    private readonly GenerateDailyTrackingExportUseCase _exportUseCase;
    private readonly Integrations.Notion.INotionClient _notionClient;
    private readonly ILogger<SyncDailyTrackingToNotionUseCase> _logger;

    public SyncDailyTrackingToNotionUseCase(
        GenerateDailyTrackingExportUseCase exportUseCase,
        Integrations.Notion.INotionClient notionClient,
        ILogger<SyncDailyTrackingToNotionUseCase> logger)
    {
        _exportUseCase = exportUseCase;
        _notionClient = notionClient;
        _logger = logger;
    }

    public async Task<int> ExecuteAsync(
        string sttAuthorization,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        var entries = await _exportUseCase.ExecuteAsync(sttAuthorization, from, to, cancellationToken);

        var synced = 0;

        foreach (var entry in entries)
        {
            try
            {
                var existingPageId = await _notionClient.FindPageByDateAsync(entry.Date, cancellationToken);

                if (existingPageId is not null)
                {
                    await _notionClient.UpdatePageAsync(existingPageId, entry.Steps, entry.Calories, entry.Burned, entry.SleepHours, cancellationToken);
                    _logger.LogDebug("Updated Notion page for {Date}", entry.Date);
                }
                else
                {
                    await _notionClient.CreatePageAsync(entry.Date, entry.Steps, entry.Calories, entry.Burned, entry.SleepHours, cancellationToken);
                    _logger.LogDebug("Created Notion page for {Date}", entry.Date);
                }

                synced++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to sync Notion page for {Date}", entry.Date);
            }
        }

        _logger.LogInformation("Synced {Count}/{Total} days to Notion", synced, entries.Count);
        return synced;
    }
}