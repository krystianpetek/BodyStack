namespace BodyStack.Server.Domain.Telegram;

public sealed class TelegramSettings
{
    public Guid Id { get; set; }
    public required string UserId { get; set; }
    public required string ChatId { get; set; }
    public bool NotificationsEnabled { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
