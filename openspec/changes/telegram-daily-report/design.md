## Context

Aplikacja BodyStack to personalny dashboard zdrowotny agregujący dane z Fitatu (odżywianie) i Suunto (aktywność/sen). Użytkownik chce otrzymywać codziennie o 10:00 automatyczny raport na Telegram z metrykami z poprzedniego dnia:
- Spalone kalorie z Suunto (treningi)
- Zjedzone kalorie z Fitatu
- Sen nocny z Suunto
- Liczba kroków z Suunto

Obecnie brak jest:
- Integracji z Telegram Bot API
- Mechanizmu scheduled jobs (cron-like)
- Repozytorium do przechowywania chat_id użytkownika

## Goals / Non-Goals

**Goals:**
1. Dodać integrację z Telegram Bot API do wysyłania wiadomości
2. Stworzyć background worker do wysyłania raportów o 10:00 dziennie
3. Umożliwić użytkownikowi skonfigurowanie powiadomień (włączenie/wyłączenie, ustawienie chat_id)
4. Zintegrować istniejące use cases: SuuntoGetWorkoutsUseCase, FitatuGetDayUseCase, SuuntoGetDailySleepSummaryUseCase, SuuntoGetDailyActivitySummaryUseCase

**Non-Goals:**
- Obsługa wielu użytkowników (MVP: jeden użytkownik)
- Wiadomości interaktywne (tylko one-way notifications)
- Obsługa grup Telegram
- Webhooki od Telegram (tylko wysyłanie)
- Zmiana istniejących API Fitatu/Suunto

## Decisions

### D1: Sposób autentykacji w background job
**Wybór:** Użyć istniejącego mechanizmu JWT token (sttauthorization header) przechowywanego w bazie danych

**Uzasadnienie:** 
- Fitatu używa session z protected tokens w bazie
- Suunto używa sttauthorization header w requestach
- Istnieje już wzorzec w FitatuMonthRecalculationWorker
- Background worker musi mieć dostęp do tokenów użytkownika

**Alternatywy rozważane:**
- HTTP-only cookie - nie działa dla background jobs
- API key w configuration - nie jest per-user

### D2: Mechanizm harmonogramowania
**Wybór:** ASP.NET Core BackgroundService z Timer (lub Quartz.NET)

**Uzasadnienie:**
- Istniejący wzorzec: FitatuMonthRecalculationWorker używa BackgroundService + IBackgroundTaskQueue
- Proste do wdrożenia bez dodatkowych zależności
- Wystarczające dla jednego jobu dziennie

**Alternatywy rozważane:**
- Hangfire - overkill dla jednego jobu
- Quartz.NET - większa złożoność
- Cron z cronexpension - wymaga dodatkowej biblioteki

### D3: Format raportu
**Wybór:** Prosty tekst z emoji i formatowaniem

**Uzasadnienie:**
- Telegram Bot API wspiera HTML/Markdown
- Użytkownik chce szybkiego przeglądu metryk
- Łatwiejsze future extension

**Alternatywy rozważane:**
- Markdown z obrazkami - zbyt skomplikowane dla MVP
- HTML z CSS - nie wszystkie klienty obsługują

### D4: Gdzie przechowywać chat_id
**Wybór:** Nowa tabela w SQLite (UserSettings lub TelegramSettings)

**Uzasadnienie:**
- FitatuSession już istnieje i przechowuje dane sesji
- Prosta rozbudowa schematu
- Entity Framework Core łatwo to obsłuży

**Alternatywy rozważane:**
- W configuration - nie jest per-user dla MVP
- W osobnej bazie - overkill

### D5: Architektura modułów
**Wybór:** Nowe warstwy w istniejącej strukturze Clean Architecture

```
BodyStack.Server/
├── Application/
│   ├── Telegram/
│   │   ├── GenerateDailyReportUseCase.cs
│   │   └── ITelegramBotClient.cs (abstraction)
├── Domain/
│   └── Telegram/
│       └── TelegramSettings.cs (entity)
├── Infrastructure/
│   ├── Persistence/
│   │   ├── TelegramSettingsRepository.cs
│   │   └── Entities/
│   │       └── TelegramSettings.cs
│   ├── Integrations/
│   │   └── Telegram/
│   │       └── TelegramBotClient.cs (implementation)
│   └── Background/
│       └── DailyReportScheduler.cs
└── Api/
    └── Telegram/
        └── TelegramEndpoints.cs
```

## Risks / Trade-offs

1. **[Risk]** Suunto API może nie zwrócić danych za poprzedni dzień od razu rano
   - **[Mitigation]** Dodać retry logic lub fallback do cache, wysłać raport nawet z pustymi danymi z ostrzeżeniem

2. **[Risk]** Tokeny użytkownika mogą wygasnąć w nocy
   - **[Mitigation]** Refresh token przed każdym requestem (już obsłużone w istniejących use cases)

3. **[Risk]** Bot API ma limity rate limiting
   - **[Mitigation]** Tylko 1 wiadomość dziennie, nie powinno być problemu

4. **[Risk]** Czas serwera może różnić się od czasu użytkownika
   - **[Mitigation]** Użyć UTC dla harmonogramu, raportować dla "poprzedniego dnia" w UTC

5. **[Risk]** Brak obsługi błędów w background workerze
   - **[Mitigation]** Dodać logging i opcjonalnie notification o błędzie

## Migration Plan

1. **Faza 1: Infrastruktura**
   - Dodać nową encję TelegramSettings do EF Core
   - Utworzyć migrację bazy danych
   - Dodać ITelegramBotClient abstraction

2. **Faza 2: Use Cases**
   - Utworzyć GenerateDailyReportUseCase
   - Zintegrować istniejące use cases (SuuntoGetWorkoutsUseCase, etc.)

3. **Faza 3: Background Worker**
   - Utworzyć DailyReportScheduler (BackgroundService)
   - Skonfigurować timer na 10:00 UTC

4. **Faza 4: API Endpoints**
   - Dodać endpoint do ustawiania chat_id
   - Dodać endpoint do włączania/wyłączania powiadomień
   - Dodać endpoint do testowania (wysyłka testowego raportu)

5. **Faza 5: Konfiguracja**
   - Dodać konfigurację bot token do appsettings
   - Walidacja tokenu przy starcie

## Open Questions

1. Czy użytkownik chce raport o 10:00 czasu lokalnego czy UTC?
   - Proponuj: UTC, użytkownik może dostosować

2. Czy raport ma być wysyłany również w weekendy?
   - Proponuj: Tak, domyślnie codziennie

3. Jak użytkownik ma ustawić chat_id?
   - Opcja A: Użytkownik pisze do bota, bot automatycznie rejestruje chat_id
   - Opcja B: Manualna konfiguracja przez API
   - Proponuj: Opcja A - prostsze UX

4. Czy chat_id ma być powiązany z kontem użytkownika (JWT)?
   - Tak, zabezpieczenie przez JWT authentication

5. Co jeśli użytkownik nie ma danych z któregoś źródła?
   - Wyświetlić "Brak danych" zamiast wartości
