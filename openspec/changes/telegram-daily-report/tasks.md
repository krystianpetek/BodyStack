## 1. Infrastructure - Database & Configuration

- [x] 1.1 Add Telegram bot token configuration to appsettings.json
- [x] 1.2 Create TelegramSettings entity in Domain/Telegram/TelegramSettings.cs
- [x] 1.3 Create TelegramSettings table migration in Infrastructure/Persistence/Entities/
- [x] 1.4 Add ITelegramSettingsRepository interface in Application/Telegram/
- [x] 1.5 Implement TelegramSettingsRepository in Infrastructure/Persistence/

## 2. Infrastructure - Telegram Bot Integration

- [x] 2.1 Create ITelegramBotClient abstraction in Application/Telegram/
- [x] 2.2 Create TelegramBotClientOptions configuration class
- [x] 2.3 Implement TelegramBotClient in Infrastructure/Integrations/Telegram/
- [x] 2.4 Register Telegram services in Program.cs

## 3. Application - Use Cases

- [x] 3.1 Create GenerateDailyReportUseCase in Application/Telegram/
- [x] 3.2 Implement data fetching from SuuntoGetWorkoutsUseCase (burned calories)
- [x] 3.3 Implement data fetching from FitatuGetDayUseCase (eaten calories)
- [x] 3.4 Implement data fetching from SuuntoGetDailySleepSummaryUseCase (night sleep)
- [x] 3.5 Implement data fetching from SuuntoGetDailyActivitySummaryUseCase (steps)
- [x] 3.6 Implement report message formatting (Polish with emoji)

## 4. Infrastructure - Background Worker

- [x] 4.1 Create DailyReportScheduler in Infrastructure/Background/
- [x] 4.2 Implement timer logic for 10:00 UTC daily execution
- [x] 4.3 Implement fetching all users with enabled notifications
- [x] 4.4 Register DailyReportScheduler in Program.cs
- [x] 4.5 Add error handling and logging

## 5. API Endpoints

- [x] 5.1 Create Telegram endpoints file in Api/Telegram/
- [x] 5.2 Implement GET /api/telegram/settings endpoint
- [x] 5.3 Implement PATCH /api/telegram/settings endpoint
- [x] 5.4 Implement POST /api/telegram/test-report endpoint
- [x] 5.5 Map endpoints in Program.cs

## 6. Telegram Bot Webhook

- [x] 6.1 Create TelegramWebhookController for bot commands
- [x] 6.2 Implement /start command handler (register chat_id)
- [x] 6.3 Register webhook endpoint in Program.cs
- [x] 6.4 Configure webhook URL in appsettings

## 7. Testing

- [x] 7.1 Write unit tests for GenerateDailyReportUseCase
- [x] 7.2 Write unit tests for TelegramBotClient
- [x] 7.3 Write integration tests for Telegram API endpoints
- [x] 7.4 Write unit tests for DailyReportScheduler

## 8. Documentation & Cleanup

- [x] 8.1 Add README documentation for Telegram integration
- [x] 8.2 Verify all specs requirements are covered by tasks
- [x] 8.3 Code review and refactoring if needed
