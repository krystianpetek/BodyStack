namespace BodyStack.Server.Integrations.Notion;

public sealed class NotionOptions
{
    public required string ApiKey { get; init; }
    public required string DatabaseId { get; init; }
}