using BodyStack.Server.Application.Telegram;
using BodyStack.Server.Domain.Telegram;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Infrastructure.Persistence;

public sealed class TelegramSettingsRepository : ITelegramSettingsRepository
{
    private readonly AppDbContext _db;

    public TelegramSettingsRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<TelegramSettingsDto?> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("UserId is required.", nameof(userId));
        }

        var entity = await _db.TelegramSettings
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        return new TelegramSettingsDto(
            entity.UserId,
            entity.ChatId,
            entity.NotificationsEnabled,
            entity.CreatedAt,
            entity.UpdatedAt);
    }

    public async Task<IReadOnlyList<TelegramSettingsDto>> GetAllEnabledAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _db.TelegramSettings
            .AsNoTracking()
            .Where(x => x.NotificationsEnabled)
            .ToListAsync(cancellationToken);

        return entities
            .Select(e => new TelegramSettingsDto(
                e.UserId,
                e.ChatId,
                e.NotificationsEnabled,
                e.CreatedAt,
                e.UpdatedAt))
            .ToList();
    }

    public async Task UpsertAsync(string userId, string chatId, bool notificationsEnabled, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("UserId is required.", nameof(userId));
        }

        if (string.IsNullOrWhiteSpace(chatId))
        {
            throw new ArgumentException("ChatId is required.", nameof(chatId));
        }

        var now = DateTimeOffset.UtcNow;
        var existing = await _db.TelegramSettings.SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        if (existing is null)
        {
            _db.TelegramSettings.Add(new TelegramSettings
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ChatId = chatId,
                NotificationsEnabled = notificationsEnabled,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }
        else
        {
            existing.ChatId = chatId;
            existing.NotificationsEnabled = notificationsEnabled;
            existing.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateNotificationsEnabledAsync(string userId, bool enabled, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("UserId is required.", nameof(userId));
        }

        var existing = await _db.TelegramSettings.SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        if (existing is null)
        {
            throw new InvalidOperationException($"Telegram settings not found for user {userId}");
        }

        existing.NotificationsEnabled = enabled;
        existing.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
    }
}
