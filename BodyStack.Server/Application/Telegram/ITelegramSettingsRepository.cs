namespace BodyStack.Server.Application.Telegram;

public interface ITelegramSettingsRepository
{
    Task<TelegramSettingsDto?> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    
    Task<IReadOnlyList<TelegramSettingsDto>> GetAllEnabledAsync(CancellationToken cancellationToken = default);
    
    Task UpsertAsync(string userId, string chatId, bool notificationsEnabled, CancellationToken cancellationToken = default);
    
    Task UpdateNotificationsEnabledAsync(string userId, bool enabled, CancellationToken cancellationToken = default);
}

public sealed record TelegramSettingsDto(string UserId, string ChatId, bool NotificationsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
