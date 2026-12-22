namespace BodyStack.Server.Application.Telegram;

public interface ITelegramMessagingClient
{
    Task SendMessageAsync(string chatId, string text, CancellationToken cancellationToken = default);
    
    Task SendMessageWithMarkdownAsync(string chatId, string markdownText, CancellationToken cancellationToken = default);
    
    Task<long?> GetMeAsync(CancellationToken cancellationToken = default);
}
