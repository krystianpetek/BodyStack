using BodyStack.Server.Application.Telegram;

namespace BodyStack.Server.Infrastructure.Integrations.TelegramBot;

/// <summary>
/// No-op implementation of ITelegramMessagingClient used when bot token is not configured.
/// All operations log a warning and do nothing.
/// </summary>
internal sealed class NullTelegramMessagingClient : ITelegramMessagingClient
{
    private readonly ILogger<NullTelegramMessagingClient> _logger;

    public NullTelegramMessagingClient(ILogger<NullTelegramMessagingClient> logger)
    {
        _logger = logger;
    }

    public Task SendMessageAsync(string chatId, string text, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Telegram bot token not configured. Message to {ChatId} was not sent.", chatId);
        return Task.CompletedTask;
    }

    public Task SendMessageWithMarkdownAsync(string chatId, string markdownText, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Telegram bot token not configured. Markdown message to {ChatId} was not sent.", chatId);
        return Task.CompletedTask;
    }

    public Task<long?> GetMeAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Telegram bot token not configured. GetMe returning null.");
        return Task.FromResult<long?>(null);
    }
}
