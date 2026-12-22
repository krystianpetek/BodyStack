namespace BodyStack.Server.Integrations.Notion;

public interface INotionClient
{
    Task<string?> FindPageByDateAsync(string date, CancellationToken cancellationToken = default);
    Task<string> CreatePageAsync(string date, int? steps, decimal? calories, double? burned, double? sleepNightHours, CancellationToken cancellationToken = default);
    Task UpdatePageAsync(string pageId, int? steps, decimal? calories, double? burned, double? sleepNightHours, CancellationToken cancellationToken = default);
}