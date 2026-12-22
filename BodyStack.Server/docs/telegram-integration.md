# Telegram Daily Report Integration

## Overview

This integration allows users to receive daily health reports via Telegram. Reports are automatically sent at 10:00 UTC and include:
- Burned calories from Suunto workouts
- Eaten calories from Fitatu
- Night sleep from Suunto
- Step count from Suunto

## Setup

### 1. Configure Telegram Bot Token

Add the following to `appsettings.json`:

```json
{
  "Telegram": {
    "BotToken": "YOUR_BOT_TOKEN",
    "WebhookUrl": "https://yourdomain.com"
  }
}
```

To get a bot token:
1. Open Telegram and search for @BotFather
2. Use `/newbot` command to create a new bot
3. Copy the token provided by BotFather

### 2. Set Webhook (Production)

For the bot to receive commands, set up a webhook:

```bash
curl -X POST "https://api.telegram.org/bot<YOUR_BOT_TOKEN>/setWebhook" \
  -d "url=https://yourdomain.com/api/telegram/webhook"
```

## Usage

### Bot Commands

| Command | Description |
|---------|-------------|
| `/start` | Register your Telegram account |
| `/enable` | Enable daily reports |
| `/disable` | Disable daily reports |
| `/test` | Get help about test reports |
| `/help` | Show help message |

### REST API

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/api/telegram/settings` | GET | Get your notification settings |
| `/api/telegram/settings` | PATCH | Enable/disable notifications |
| `/api/telegram/test-report` | POST | Send a test report |

#### Example: Enable Notifications

```bash
curl -X PATCH https://localhost:5001/api/telegram/settings \
  -H "Content-Type: application/json" \
  -d '{"enabled": true}' \
  -H "Authorization: Bearer <your_jwt_token>"
```

#### Example: Send Test Report

```bash
curl -X POST https://localhost:5001/api/telegram/test-report \
  -H "Authorization: Bearer <your_jwt_token>"
```

## How It Works

1. **Registration**: User sends `/start` to the bot, which saves their Telegram chat_id
2. **Enabling**: User sends `/enable` or uses the API to enable notifications
3. **Daily Report**: At 10:00 UTC, the `DailyReportScheduler` background service:
   - Fetches all users with enabled notifications
   - For each user, retrieves data from:
     - Suunto workouts (burned calories)
     - Fitatu (eaten calories)
     - Suunto sleep (night sleep)
     - Suunto activity (steps)
   - Sends formatted report to user's Telegram

## Report Format

```
📊 *Raport dzienny - 2024-01-15*

🔥 Spalone kalorie: 500 kcal
🍽️ Zjedzone kalorie: 2000 kcal
😴 Sen nocny: 7h 30min
👣 Kroki: 10000
```

## Architecture

```
BodyStack.Server/
├── Application/Telegram/
│   ├── GenerateDailyReportUseCase.cs    # Report generation logic
│   ├── ITelegramMessagingClient.cs      # Telegram API abstraction
│   └── ITelegramSettingsRepository.cs  # User settings storage
├── Infrastructure/
│   ├── Background/
│   │   └── DailyReportScheduler.cs     # 10:00 UTC daily job
│   ├── Integrations/TelegramBot/
│   │   └── TelegramMessagingClient.cs  # Telegram Bot API client
│   └── Persistence/
│       └── TelegramSettingsRepository.cs
└── Api/Telegram/
    ├── TelegramEndpoints.cs             # REST API
    └── TelegramWebhookController.cs     # Bot webhook
```

## Error Handling

- If data is unavailable from an external service, the report shows "brak danych"
- Failed message sends are logged but don't stop other reports
- Invalid tokens at startup prevent the scheduler from starting

## Testing

Run unit tests:

```bash
cd BodyStack.Server.Tests
dotnet test --filter "FullyQualifiedName~Telegram"
```
