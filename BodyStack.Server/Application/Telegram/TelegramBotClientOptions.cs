namespace BodyStack.Server.Application.Telegram;

public sealed class TelegramMessagingOptions
{
    public required string BotToken { get; init; }
    public string? WebhookUrl { get; init; }
}
