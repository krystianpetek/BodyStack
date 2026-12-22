using BodyStack.Server.Application.Telegram;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BodyStack.Server.Tests.Infrastructure.Persistence;

public class TelegramSettingsRepositoryTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly TelegramSettingsRepository _repository;

    public TelegramSettingsRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _db = new AppDbContext(options);
        _repository = new TelegramSettingsRepository(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
    }

    [Fact]
    public async Task GetByUserIdAsync_With_Empty_Database_Returns_Null()
    {
        var result = await _repository.GetByUserIdAsync("testuser");
        Assert.Null(result);
    }

    [Fact]
    public async Task UpsertAsync_Creates_New_Settings_When_Not_Exists()
    {
        await _repository.UpsertAsync("testuser", "123456", true);

        var saved = await _db.TelegramSettings.FirstOrDefaultAsync(s => s.UserId == "testuser");
        Assert.NotNull(saved);
        Assert.Equal("testuser", saved.UserId);
        Assert.Equal("123456", saved.ChatId);
        Assert.True(saved.NotificationsEnabled);
    }

    [Fact]
    public async Task UpsertAsync_Updates_Existing_Settings()
    {
        await _repository.UpsertAsync("testuser", "123456", false);
        
        await _repository.UpsertAsync("testuser", "789012", true);

        var saved = await _db.TelegramSettings.FirstOrDefaultAsync(s => s.UserId == "testuser");
        Assert.NotNull(saved);
        Assert.Equal("789012", saved.ChatId);
        Assert.True(saved.NotificationsEnabled);
    }

    [Fact]
    public async Task UpdateNotificationsEnabledAsync_Updates_Flag()
    {
        await _repository.UpsertAsync("testuser", "123456", false);

        await _repository.UpdateNotificationsEnabledAsync("testuser", true);

        var saved = await _db.TelegramSettings.FirstOrDefaultAsync(s => s.UserId == "testuser");
        Assert.NotNull(saved);
        Assert.True(saved.NotificationsEnabled);
    }

    [Fact]
    public async Task UpdateNotificationsEnabledAsync_Throws_When_Not_Found()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _repository.UpdateNotificationsEnabledAsync("nonexistent", true));
    }

    [Fact]
    public async Task GetAllEnabledAsync_Returns_Only_Enabled_Settings()
    {
        await _repository.UpsertAsync("user1", "111", true);
        await _repository.UpsertAsync("user2", "222", false);
        await _repository.UpsertAsync("user3", "333", true);

        var result = await _repository.GetAllEnabledAsync();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, r => r.UserId == "user1");
        Assert.Contains(result, r => r.UserId == "user3");
        Assert.DoesNotContain(result, r => r.UserId == "user2");
    }

    [Fact]
    public async Task GetByUserIdAsync_Returns_Settings_When_Exists()
    {
        await _repository.UpsertAsync("testuser", "123456", true);

        var result = await _repository.GetByUserIdAsync("testuser");

        Assert.NotNull(result);
        Assert.Equal("testuser", result.UserId);
        Assert.Equal("123456", result.ChatId);
        Assert.True(result.NotificationsEnabled);
    }

    [Fact]
    public async Task GetByUserIdAsync_With_Empty_UserId_Throws_ArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _repository.GetByUserIdAsync(""));
    }

    [Fact]
    public async Task UpsertAsync_With_Empty_UserId_Throws_ArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _repository.UpsertAsync("", "123", true));
    }

    [Fact]
    public async Task UpsertAsync_With_Empty_ChatId_Throws_ArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _repository.UpsertAsync("user", "", true));
    }
}
