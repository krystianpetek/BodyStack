# BodyStack — Architecture & Project Documentation

## Overview

BodyStack is a health & fitness data aggregation platform that integrates with **Suunto** (activity, sleep, workouts, BMR) and **Fitatu** (nutrition tracking) to provide a unified dashboard. A **Telegram bot** delivers daily reports combining data from both sources.

---

## Tech Stack

| Layer | Technology |
|-------|-----------|
| **Backend** | .NET 10 (ASP.NET Core Minimal APIs), C# 13 |
| **Frontend** | React 19 + TypeScript 5.9, Vite 7, Tailwind CSS 4 |
| **Database** | PostgreSQL 16 (Docker, port 12334), EF Core 10 |
| **Realtime** | SignalR (user-isolated progress updates) |
| **Reactive** | System.Reactive (RX.NET) for streaming API calls |
| **Resilience** | Polly (retry + timeout policies) |
| **i18n** | i18next (EN/PL, inline resources) |
| **Security** | ASP.NET Data Protection (encrypted token storage) |
| **Testing** | Vitest + React Testing Library (frontend), xUnit (backend) |

---

## Repository Structure

```
BodyStack/
├── BodyStack.Server/              # .NET backend
│   ├── Api/                       # HTTP response DTOs
│   │   ├── Fitatu/                #   FitatuLoginRequest/Response, FitatuDayResponse, FitatuTotals, FitatuMonthStatus API shapes
│   │   ├── Suunto/                #   SuuntoDailyActivityResponse, SuuntoDailySleepResponse, SuuntoWorkoutResponse
│   │   └── Telegram/              #   TelegramEndpoints (Webhook + Settings API)
│   ├── Application/               # Use cases (business logic)
│   │   ├── Fitatu/                #   Login, GetDay, ExportCSV, MonthRecalc, session/month repositories interfaces
│   │   ├── Suunto/                #   DailyActivity, DailySleep, Workouts, DailySummary (BMR+activity+workouts), UserProfile, models
│   │   └── Telegram/              #   GenerateDailyReport, ITelegramMessagingClient, ITelegramSettingsRepository
│   ├── Domain/                    # Domain models & services
│   │   ├── Exceptions/            #   DomainException hierarchy (FitatuSessionNotFound, IntegrationApi, MonthExportIncomplete, UnauthorizedIntegration)
│   │   ├── Fitatu/                #   DayComputedResult/Totals, MealComputedTotals, FitatuDayPlanTotalsCalculator
│   │   ├── Services/              #   BmrCalculator (Mifflin-St Jeor)
│   │   └── Telegram/              #   TelegramSettings entity
│   ├── Infrastructure/             # Infrastructure concerns
│   │   ├── Background/            #   DailyReportScheduler (12:40 UTC), FitatuMonthRecalculationWorker, IBackgroundTaskQueue
│   │   ├── Http/Resilience/       #   Polly policies (retry, timeout, streaming, combined)
│   │   ├── Integrations/TelegramBot/ # TelegramBotClientImpl (Telegram.Bot SDK)
│   │   ├── Persistence/           #   AppDbContext, entities (FitatuSession, MonthDaySummary, TelegramSettings), repositories
│   │   └── Security/              #   TokenProtector (ASP.NET Data Protection)
│   ├── Integrations/               # External API clients
│   │   ├── Fitatu/                #   IFitatuClient, FitatuClient (reactive HTTP, Polly-wrapped), FitatuOptions, FitatuLoginResult
│   │   └── Suunto/                #   ActivityExport, SleepExport, Workout, User clients (NDJSON streaming + JSON)
│   ├── Migrations/                 # EF Core migrations
│   ├── Realtime/                   # FitatuMonthHub (SignalR), StreamingProgress
│   ├── Security/                   # JwtParser
│   ├── Program.cs                  # All DI registrations + endpoint definitions (Minimal API)
│   ├── appsettings.json            # Configuration (DB connection, Fitatu API keys, Telegram bot token)
│   └── BodyStack.Server.csproj     # .NET 10, EF Core, Npgsql, Polly, System.Reactive, Telegram.Bot
│
├── bodystack.client/               # React SPA
│   └── src/
│       ├── api/                    #   fitatuApi.ts, suuntoApi.ts, errorHandling.ts
│       ├── components/
│       │   ├── integration/        #     FitatuInlineLogin, SuuntoInlineLogin, IntegrationSelector
│       │   ├── layout/             #     AppLayout, SidebarNav, TopBar
│       │   ├── suunto/             #     DailySummaryWithWorkouts, SuuntoDailyEnergySummary, WorkoutList/Card
│       │   └── ui/                 #     Badge, Card, ProgressBar, StatCard
│       ├── hooks/                  #   useIntegrationsAuth, useTheme
│       ├── landing/                #   HeroSection, FeaturesSection, PricingSection, FaqSection, CtaSection, Header/Footer
│       ├── pages/
│       │   ├── suunto/             #     SuuntoPage, SuuntoLoginPage (commented), activity/ActivityPage, sleep/SleepPage
│       │   └── template/           #     TemplatePage (scaffold)
│       ├── providers/              #   ThemeProvider
│       ├── realtime/               #   useFitatuMonthHub (SignalR client)
│       ├── styles/                 #   constants.ts (Tailwind class presets)
│       ├── types/                  #   suunto.ts (workout, profile, energy summary types)
│       └── utils/                  #   date.ts (format/parse helpers)
│
├── BodyStack.Server.Tests/        # Backend test project
├── docs/                           # Documentation (EXCEPTIONS, SIGNALR-ISOLATION)
├── openspec/                       # OpenSpec change management
├── docker-compose.yml              # PostgreSQL 16 (port 12334)
├── BodyStack.slnx                  # .NET solution file
└── package.json                    # Root npm (references client)
```

---

## Database Schema

### `fitatu_sessions`
| Column | Type | Constraints |
|--------|------|------------|
| Id | UUID | PK |
| FitatuUserId | string | Required, Unique |
| TokenProtected | string | Required (encrypted via Data Protection) |
| RefreshTokenProtected | string | Required (encrypted) |
| UpdatedAt | DateTimeOffset | Required, Indexed |

### `month_day_summaries`
| Column | Type | Constraints |
|--------|------|------------|
| Id | UUID | PK |
| FitatuUserId | string | Required |
| YearMonth | string | Required |
| Date | string | Required (yyyy-MM-dd) |
| Energy | decimal(18,2) | kcals |
| Protein | decimal(18,2) | grams |
| Fat | decimal(18,2) | grams |
| Carbohydrate | decimal(18,2) | grams |
| Fiber | decimal(18,2) | grams |
| Sugars | decimal(18,2) | grams |
| Salt | decimal(18,2) | grams |
| Status | string | Required (Pending/Ready/Error) |
| ErrorMessage | string | Nullable |
| UpdatedAt | DateTimeOffset | Required |

Unique index on `(FitatuUserId, Date)`.

### `telegram_settings`
| Column | Type | Constraints |
|--------|------|------------|
| Id | UUID | PK |
| UserId | string | Required, Unique |
| ChatId | string | Required |
| NotificationsEnabled | bool | Required |
| CreatedAt | DateTimeOffset | Required |
| UpdatedAt | DateTimeOffset | Required |

---

## API Endpoints

### Fitatu

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/fitatu/login` | Login (username+password), stores encrypted session |
| POST | `/api/fitatu/logout` | Clear session |
| GET | `/api/fitatu/session` | Get current session info |
| GET | `/api/fitatu/day/{date}` | Get day nutrition data (yyyy-MM-dd) |
| POST | `/api/fitatu/month/{yearMonth}/recalculate` | Start background month recalculation |
| GET | `/api/fitatu/month/{yearMonth}/statuses` | Get month day statuses |
| GET | `/api/fitatu/export/day/{date}` | CSV export (single day) |
| GET | `/api/fitatu/export/month/{yearMonth}` | CSV export (full month) |

### Suunto

| Method | Endpoint | Description | Auth |
|--------|----------|-------------|------|
| GET | `/api/suunto/activity/daily` | Daily activity (steps, energy, HR, HRV) | `sttauthorization` header |
| GET | `/api/suunto/sleep/daily` | Daily sleep (total, night, nap) | `sttauthorization` header |
| GET | `/api/suunto/workouts` | All workouts with date filtering | `sttauthorization` header |
| GET | `/api/suunto/daily-summary` | Combined BMR+activity+workout calories | `sttauthorization` header + query params |
| GET | `/api/suunto/user/profile` | User profile (weight, height, age, gender) | `sttauthorization` header |

**Query params for Suunto endpoints:**
- `from`, `to` — date range (yyyy-MM-dd)
- `ttlMinutes` — cache TTL (1-1440 min, default 15)
- Daily summary additionally requires: `date`, `weightKg`, `heightCm`, `age`, `gender`

### Telegram

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/telegram/settings` | Get notification settings for user |
| PATCH | `/api/telegram/settings` | Update notification settings |
| POST | `/api/telegram/test-report` | Send test daily report |

### Other

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/health` | Health check |
| — | `/hubs/fitatu-month` | SignalR hub for real-time recalc progress |

---

## Integration Architecture

### Fitatu (Nutrition Tracking)

**Auth flow:**
1. User enters credentials → `POST /api/fitatu/login`
2. Backend calls Fitatu API → gets JWT token + refresh token
3. Tokens encrypted via ASP.NET Data Protection → stored in `fitatu_sessions` table
4. Subsequent calls decrypt token → pass as Bearer to Fitatu API

**API base:** `https://en-gb.fitatu.com`
- Login: `POST /api/login` (form-encoded, api-key + api-secret headers)
- Day data: `GET /api/diet-and-activity-plan/{userId}/day/{date}` (Bearer token)

**Data flow:**
- Single day: Fetched live from Fitatu API → computed by `FitatuDayPlanTotalsCalculator` → returned as JSON
- Month recalculation: `FitatuMonthRecalculationWorker` iterates day-by-day → calls API → computes → persists to `MonthDaySummaries` table → sends SignalR progress updates
- CSV export: Reads from `MonthDaySummaries` (ready status required for month export)

**Nutrition computation:** `FitatuDayPlanTotalsCalculator.Compute()` parses the Fitatu JSON `dietPlan` object, iterating 6 meal slots (breakfast, second_breakfast, lunch, dinner, snack, supper) and summing per-meal + daily totals for: energy, protein, fat, carbohydrate, fiber, sugars, salt.

### Suunto (Activity, Sleep, Workouts, BMR)

**Auth flow:**
- Suunto uses `sttauthorization` header passed from client localStorage
- No server-side session storage — token is per-request, stateless

**API base:** `https://247.sports-tracker.com` (activity/sleep) + `https://api.sports-tracker.com` (workouts/profile)

**Data flow:**
- **Activity:** `SuuntoActivityExportClient` → NDJSON stream from `/v1/activity/export` → file cache → `SuuntoGetDailyActivitySummaryUseCase` aggregates per day (steps, energy J→kcal, avg HR/HRV, samples)
- **Sleep:** `SuuntoSleepExportClient` → NDJSON from `/v1/sleep/export` + `/v1/sleepstages/export` → dedup by `(sleepId, isNap)` keeping longest → aggregate per day (total/night/nap seconds, session counts)
- **Workouts:** `SuuntoWorkoutClient` → JSON from `/apiserver/v1/workouts?limit=1000000` → filtered by date range
- **Profile:** `SuuntoUserClient` → JSON from `/apiserver/v1/user/settings` → weight(kg), height(cm), age(from birthdate), gender
- **Daily Summary:** `SuuntoGetDailySummaryUseCase` → combines BMR (Mifflin-St Jeor from profile) + activity calories + workout calories

**Caching strategy:**
1. MemoryCache (IMemoryCache) with configurable TTL (1 min to 24 hours)
2. File cache at `{AppContext.BaseDirectory}/cache/suunto/` as `.ndjson` + `.meta` timestamp files
3. On cache miss → stream from API → decompress gzip → persist to file cache → parse

### Telegram (Daily Reports)

**Report generation:** `GenerateDailyReportUseCase` combines:
- From Suunto: burned calories (workouts), night sleep (seconds → h:mm), steps
- From Fitatu: eaten calories (kcal)

**Schedule:** `DailyReportScheduler` runs at 12:40 UTC daily, sends to all users with `NotificationsEnabled = true`.

**Report format (MarkdownV2):**
```
📊 *Raport dzienny - 2025-01-01*

🔥 Spalone kalorie: 2450 kcal
🍽️ Zjedzone kalorie: 2100 kcal
😴 Sen nocny: 7h 40min
👣 Kroki: 8 500
```

---

## Frontend Architecture

### Provider Hierarchy
```
BrowserRouter
  └─ ThemeProvider (light/dark, localStorage: bodystack.theme)
      └─ IntegrationsAuthProvider
              └─ App
```

### Routing
| Path | Component | Layout |
|------|-----------|--------|
| `/` | LandingPage | Standalone |
| `/dashboard` | DashboardShell(fitatu) | AppLayout |
| `/dashboard/fitatu` | DashboardShell(fitatu) | AppLayout |
| `/dashboard/suunto` | DashboardShell(suunto) | AppLayout |
| `/dashboard/template` | DashboardShell(template) | AppLayout |

### Auth State
- **Fitatu:** Server-side session (encrypted tokens in DB). Checked via `GET /api/fitatu/session`. Logout clears DB session.
- **Suunto:** Client-side `sttauthorization` token stored in `localStorage` under key `suunto.sstauthorization`. Passed as HTTP header.

### Real-time Updates
- SignalR connection to `/hubs/fitatu-month` with auto-reconnect
- On connect: fetch Fitatu session → invoke `JoinUserGroup(userId)` → listen for `Progress` and `DayReady` events
- Connection state exposed via `useFitatuMonthHub()` hook

### Design System
- Tailwind CSS 4 with `dark:` variants (class-based dark mode)
- Shared style constants in `src/styles/constants.ts`: `CARD_STYLES`, `BUTTON_STYLES`, `INPUT_STYLES`, `BADGE_VARIANTS`, `LAYOUT`
- i18n with inline resources (no JSON locale files), key `bodystack.language` in localStorage

---

## Running the Project

### Prerequisites
- Node.js (LTS)
- .NET 10 SDK
- Docker (for PostgreSQL)

### Database
```bash
docker-compose up -d
# PostgreSQL on localhost:12334
# DB: bodystack, User: bodystack_user, Password: bodystack_pass
```

### Backend
```bash
cd BodyStack.Server
dotnet run
```
EF Core auto-creates the database on startup (`db.Database.EnsureCreated()`).

### Frontend
```bash
cd bodystack.client
npm install
npm run dev
```
Vite dev server proxies `/api/*` and `/hubs/*` to the .NET backend.

### Testing

**Frontend:**
```bash
cd bodystack.client
npm test          # Vitest watch mode
npm run test:run  # Single run
```

**Backend:**
```bash
cd BodyStack.Server.Tests
dotnet test
```

---

## Key Design Patterns

### Backend
- **Minimal APIs** — All endpoints defined inline in `Program.cs` (no controllers)
- **Clean Architecture-lite** — Domain → Application → Infrastructure → Integrations, with DI in `Program.cs`
- **Reactive Streams** — `System.Reactive` for Fitatu/Suunto API calls (`IObservable<T>`)
- **Background Processing** — `BackgroundTaskQueue<T>` (channel-based) + `BackgroundService` workers
- **Caching** — `IMemoryCache` + file cache for Suunto NDJSON streams
- **Token Encryption** — `IDataProtector` for Fitatu tokens (not reversible without DPAPI key)
- **Error Hierarchy** — `DomainException` base with error codes (`FITATU_SESSION_NOT_FOUND`, `MONTH_EXPORT_INCOMPLETE`, etc.)

### Frontend
- **Inline i18n** — All translations in `i18n.ts`, no JSON locale files
- **Provider Composition** — Theme + Auth providers wrapping the app
- **Integration Pattern** — `DashboardShell` + `IntegrationSelector` with per-integration auth (session vs token)
- **Style Constants** — Shared Tailwind class presets for consistent UI
- **Error Handling** — Typed `ApiError` hierarchy with `handleApiResponse()` wrapper