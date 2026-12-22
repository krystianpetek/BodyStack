## ADDED Requirements

### Requirement: User can register Telegram chat ID for notifications
The system SHALL allow authenticated users to register their Telegram chat ID for receiving notifications. The registration happens automatically when user sends /start command to the bot.

#### Scenario: User sends /start command to bot
- **WHEN** user who is authenticated in the system sends "/start" command to the Telegram bot
- **THEN** system saves user's chat_id to database associated with their account
- **AND** bot sends welcome message confirming registration

#### Scenario: User already registered sends /start
- **WHEN** already registered user sends "/start" command to the bot
- **THEN** bot sends message confirming they are already registered

### Requirement: User can enable/disable daily report notifications
The system SHALL allow users to toggle daily report notifications on or off via API endpoint.

#### Scenario: User enables notifications
- **WHEN** authenticated user calls PATCH /api/telegram/settings with {"enabled": true}
- **AND** user has registered chat_id
- **THEN** system sets notifications_enabled to true
- **AND** returns 200 OK with updated settings

#### Scenario: User disables notifications
- **WHEN** authenticated user calls PATCH /api/telegram/settings with {"enabled": false}
- **THEN** system sets notifications_enabled to false
- **AND** returns 200 OK with updated settings

#### Scenario: User tries to enable without chat_id
- **WHEN** authenticated user calls PATCH /api/telegram/settings with {"enabled": true}
- **AND** user has no registered chat_id
- **THEN** system returns 400 Bad Request with error message

### Requirement: System can send message to Telegram
The system SHALL be able to send text messages to registered Telegram chat IDs using the Bot API.

#### Scenario: Send message to registered user
- **WHEN** system calls ITelegramBotClient.SendMessageAsync with valid chat_id and message
- **THEN** Telegram API receives the message
- **AND** message is delivered to user's Telegram

#### Scenario: Send message to invalid chat_id
- **WHEN** system calls ITelegramBotClient.SendMessageAsync with invalid chat_id
- **THEN** system throws TelegramException with error code
- **AND** caller handles exception gracefully

### Requirement: Telegram bot token is configurable
The system SHALL require a valid Telegram bot token configured in application settings.

#### Scenario: Invalid token configured
- **WHEN** application starts with invalid Telegram bot token
- **THEN** application fails to start
- **AND** logs error about invalid token

#### Scenario: Valid token configured
- **WHEN** application starts with valid Telegram bot token
- **THEN** application starts successfully
- **AND** bot is ready to receive commands
