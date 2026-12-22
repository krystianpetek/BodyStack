## Why

Użytkownik potrzebuje codziennego raportu zdrowotnego wysyłanego automatycznie o 10:00 na Telegram. Raport ma zawierać kluczowe metryki z poprzedniego dnia: spalone kalorie z Suunto, zjedzone kalorie z Fitatu, sen nocny z Suunto oraz liczbę kroków z Suunto. Obecnie brak jest mechanizmu automatycznych powiadomień i integracji z Telegram.

## What Changes

- Dodanie nowej integracji z Telegram Bot API
- Dodanie systemu harmonogramowania zadań (background worker/cron)
- Utworzenie nowego use case'a do generowania raportu dziennego
- Dodanie endpointu do konfiguracji powiadomień Telegram
- Dodanie tabeli/schematu do przechowywania chat_id użytkownika

## Capabilities

### New Capabilities
- `telegram-notifications`: Integracja z Telegram Bot API do wysyłania powiadomień
- `daily-health-report`: Generowanie i wysyłanie dziennego raportu zdrowotnego o 10:00

### Modified Capabilities
- (brak)

## Impact

- Nowy moduł: `BodyStack.Server.Application.Telegram`
- Nowy moduł: `BodyStack.Server.Integrations.Telegram`
- Zmiana w istniejących use cases: wykorzystanie SuuntoGetWorkoutsUseCase, FitatuGetDayUseCase, SuuntoGetDailySleepSummaryUseCase, SuuntoGetDailyActivitySummaryUseCase
- Potencjalna zmiana w: Domain, Infrastructure (background workers)
