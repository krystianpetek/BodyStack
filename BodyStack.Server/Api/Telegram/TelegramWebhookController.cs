using BodyStack.Server.Application.Telegram;
using Microsoft.AspNetCore.Mvc;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace BodyStack.Server.Api.Telegram;

[ApiController]
public sealed class TelegramWebhookController : ControllerBase
{
    private readonly ITelegramSettingsRepository _settingsRepository;
    private readonly ITelegramMessagingClient _messagingClient;
    private readonly ILogger<TelegramWebhookController> _logger;

    private static readonly string[] AllowedUsernames = { "YOUR_TELEGRAM_USERNAME" }; // Configure in production

    public TelegramWebhookController(
        ITelegramSettingsRepository settingsRepository,
        ITelegramMessagingClient messagingClient,
        ILogger<TelegramWebhookController> logger)
    {
        _settingsRepository = settingsRepository;
        _messagingClient = messagingClient;
        _logger = logger;
    }

    [HttpPost("/api/telegram/webhook")]
    public async Task<IActionResult> Webhook([FromBody] Update update, CancellationToken cancellationToken)
    {
        if (update.Type != UpdateType.Message)
        {
            return Ok();
        }

        var message = update.Message;
        if (message?.Text is null)
        {
            return Ok();
        }

        var chatId = message.Chat.Id.ToString();
        var username = message.From?.Username;

        _logger.LogInformation("Received message from {ChatId}: {Text}", chatId, message.Text);

        switch (message.Text.Split(' ')[0].ToLowerInvariant())
        {
            case "/start":
                await HandleStartCommandAsync(chatId, username, cancellationToken);
                break;
            case "/enable":
                await HandleEnableCommandAsync(chatId, username, cancellationToken);
                break;
            case "/disable":
                await HandleDisableCommandAsync(chatId, username, cancellationToken);
                break;
            case "/test":
                await HandleTestCommandAsync(chatId, username, cancellationToken);
                break;
            case "/stop":
                await HandleStopCommandAsync(chatId, cancellationToken);
                break;
            case "/help":
                await HandleHelpCommandAsync(chatId, cancellationToken);
                break;
        }

        return Ok();
    }

    private async Task HandleStartCommandAsync(string chatId, string? username, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(username))
        {
            await _messagingClient.SendMessageAsync(
                chatId,
                "Aby używać bota, musisz mieć ustawioną nazwę użytkownika (username) w Telegram. Ustaw ją w ustawieniach Telegram.",
                cancellationToken);
            return;
        }

        await _settingsRepository.UpsertAsync(username, chatId, false, cancellationToken);

        var welcomeMessage = """
            🎉 Witaj w BodyStack Bot!

            Jesteś zarejestrowany. Teraz możesz:
            
            • Włączyć codzienne raporty: /enable
            • Wyłączyć raporty: /disable
            • Wysłać testowy raport: /test
            • Zobaczyć pomoc: /help

            Raporty są wysyłane codziennie o 10:00 UTC.
            """;

        await _messagingClient.SendMessageAsync(chatId, welcomeMessage, cancellationToken);
    }

    private async Task HandleEnableCommandAsync(string chatId, string? username, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(username))
        {
            await _messagingClient.SendMessageAsync(
                chatId,
                "Nie mogę Cię zidentyfikować. Ustaw username w Telegram.",
                cancellationToken);
            return;
        }

        var existing = await _settingsRepository.GetByUserIdAsync(username, cancellationToken);
        if (existing is null)
        {
            await _messagingClient.SendMessageAsync(
                chatId,
                "Najpierw wpisz /start aby się zarejestrować.",
                cancellationToken);
            return;
        }

        await _settingsRepository.UpdateNotificationsEnabledAsync(username, true, cancellationToken);
        await _messagingClient.SendMessageAsync(
            chatId,
            "✅ Powiadomienia włączone! Będziesz otrzymywać raporty codziennie o 10:00 UTC.",
            cancellationToken);
    }

    private async Task HandleDisableCommandAsync(string chatId, string? username, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(username))
        {
            await _messagingClient.SendMessageAsync(
                chatId,
                "Nie mogę Cię zidentyfikować. Ustaw username w Telegram.",
                cancellationToken);
            return;
        }

        var existing = await _settingsRepository.GetByUserIdAsync(username, cancellationToken);
        if (existing is null)
        {
            await _messagingClient.SendMessageAsync(
                chatId,
                "Najpierw wpisz /start aby się zarejestrować.",
                cancellationToken);
            return;
        }

        await _settingsRepository.UpdateNotificationsEnabledAsync(username, false, cancellationToken);
        await _messagingClient.SendMessageAsync(
            chatId,
            "❌ Powiadomienia wyłączone.",
            cancellationToken);
    }

    private async Task HandleTestCommandAsync(string chatId, string? username, CancellationToken cancellationToken)
    {
        await _messagingClient.SendMessageAsync(
            chatId,
            "📨 Testowy raport możesz wysłać przez aplikację web.\n\n" +
            "Idź do ustawień Telegram w aplikacji i kliknij 'Wyślij testowy raport'.\n\n" +
            "Wymaga to połączenia z Fitatu i Suunto w aplikacji.",
            cancellationToken);
    }

    private async Task HandleStopCommandAsync(string chatId, CancellationToken cancellationToken)
    {
        await _settingsRepository.UpsertAsync(chatId, chatId, false, cancellationToken);
        await _messagingClient.SendMessageAsync(
            chatId,
            "Twoje powiadomienia zostały wyłączone. Aby włączyć ponownie, wpisz /start",
            cancellationToken);
    }

    private async Task HandleHelpCommandAsync(string chatId, CancellationToken cancellationToken)
    {
        var helpMessage = """
            📖 Pomoc - BodyStack Bot

            Dostępne komendy:
            /start - Zarejestruj się
            /enable - Włącz codzienne raporty
            /disable - Wyłącz raporty
            /test - Wyślij testowy raport
            /help - Ta pomoc

            Raporty zawierają:
            • Spalone kalorie (Suunto)
            • Zjedzone kalorie (Fitatu)
            • Sen nocny (Suunto)
            • Kroki (Suunto)
            """;

        await _messagingClient.SendMessageAsync(chatId, helpMessage, cancellationToken);
    }
}
