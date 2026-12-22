using BodyStack.Server.Application.Fitatu;
using BodyStack.Server.Application.Telegram;

namespace BodyStack.Server.Api.Telegram;

public static class TelegramEndpoints
{
    public static void MapTelegramEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/telegram")
            .WithName("Telegram")
            .WithTags("Telegram");

        group.MapGet("/settings", GetSettings)
            .WithName("GetTelegramSettings");

        group.MapPatch("/settings", UpdateSettings)
            .WithName("UpdateTelegramSettings");

        group.MapPost("/test-report", SendTestReport)
            .WithName("SendTelegramTestReport");
    }

    private static async Task<IResult> GetSettings(
        HttpContext context,
        ITelegramSettingsRepository repository,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var settings = await repository.GetByUserIdAsync(userId, cancellationToken);
        if (settings is null)
        {
            return Results.Ok(new { registered = false, notificationsEnabled = false });
        }

        return Results.Ok(new
        {
            registered = true,
            notificationsEnabled = settings.NotificationsEnabled
        });
    }

    private static async Task<IResult> UpdateSettings(
        HttpContext context,
        ITelegramSettingsRepository repository,
        TelegramSettingsUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var existing = await repository.GetByUserIdAsync(userId, cancellationToken);

        if (request.Enabled && existing is null)
        {
            return Results.BadRequest(new { error = "Telegram not registered. Please send /start command to the bot first." });
        }

        if (existing is null)
        {
            return Results.BadRequest(new { error = "Telegram not registered" });
        }

        await repository.UpdateNotificationsEnabledAsync(userId, request.Enabled, cancellationToken);

        return Results.Ok(new { notificationsEnabled = request.Enabled });
    }

    private static async Task<IResult> SendTestReport(
        HttpContext context,
        ITelegramSettingsRepository settingsRepository,
        IFitatuSessionRepository fitatuSessions,
        GenerateDailyReportUseCase useCase,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(context);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var settings = await settingsRepository.GetByUserIdAsync(userId, cancellationToken);
        if (settings is null)
        {
            return Results.BadRequest(new { error = "Telegram not registered. Please send /start command to the bot first." });
        }

        var session = await fitatuSessions.GetLatestAsync(cancellationToken);
        if (session is null)
        {
            return Results.BadRequest(new { error = "Fitatu not connected. Please login to Fitatu first." });
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        try
        {
            await useCase.ExecuteForUserAsync(userId, settings.ChatId, session.Token, today, cancellationToken);
            return Results.Ok(new { status = "Test report sent" });
        }
        catch (Exception ex)
        {
            return Results.Problem(ex.Message);
        }
    }

    private static string? GetUserId(HttpContext context)
    {
        return context.User.FindFirst("sub")?.Value 
            ?? context.User.FindFirst("userId")?.Value;
    }
}

public sealed record TelegramSettingsUpdateRequest(bool Enabled);
