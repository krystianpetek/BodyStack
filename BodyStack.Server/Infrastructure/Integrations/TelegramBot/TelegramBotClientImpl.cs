using BodyStack.Server.Application.Telegram;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace BodyStack.Server.Infrastructure.Integrations.TelegramBot;

public sealed class TelegramMessagingClient : ITelegramMessagingClient
{
    private readonly TelegramBotClient _client;
    private readonly ILogger<TelegramMessagingClient> _logger;

    public TelegramMessagingClient(TelegramMessagingOptions options, ILogger<TelegramMessagingClient> logger)
    {
        if (string.IsNullOrWhiteSpace(options.BotToken))
        {
            throw new ArgumentException("Telegram bot token is required.", nameof(options));
        }

        _client = new TelegramBotClient(options.BotToken);
        _logger = logger;
    }

    public async Task SendMessageAsync(string chatId, string text, CancellationToken cancellationToken = default)
    {
        try
        {
            var chatIdParsed = ParseChatId(chatId);
            await _client.SendMessage(chatIdParsed, text, cancellationToken: cancellationToken);
            _logger.LogDebug("Message sent to chat {ChatId}", chatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send message to chat {ChatId}", chatId);
            throw;
        }
    }

    public async Task SendMessageWithMarkdownAsync(string chatId, string markdownText, CancellationToken cancellationToken = default)
    {
        try
        {
            var chatIdParsed = ParseChatId(chatId);
            await _client.SendMessage(
                chatIdParsed,
                markdownText,
                parseMode: Telegram.Bot.Types.Enums.ParseMode.MarkdownV2,
                cancellationToken: cancellationToken);
            _logger.LogDebug("Markdown message sent to chat {ChatId}", chatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send markdown message to chat {ChatId}", chatId);
            throw;
        }
    }

    public async Task<long?> GetMeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var bot = await _client.GetMe(cancellationToken);
            return bot.Id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get bot info");
            return null;
        }
    }

    private static ChatId ParseChatId(string chatId)
    {
        if (long.TryParse(chatId, out var id))
        {
            return new ChatId(id);
        }

        return new ChatId(chatId);
    }
}
