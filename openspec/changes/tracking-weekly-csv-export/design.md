## Context

Aplikacja BodyStack posiada już endpoint dzienny `/api/tracking/export` z `GenerateDailyTrackingExportUseCase` zwracającym `DailyTrackingEntry[]` (date, steps, calories, burned, sleep_night_hours, bodyweight, note). Potrzebujemy tygodniowej agregacji tych danych.

## Goals / Non-Goals

**Goals:**
1. Endpoint `GET /api/tracking/export-weekly` zwracający dane tygodniowe w formacie CSV lub JSON
2. Agregacja po tygodniach ISO (Mon–Sun, standard europejski)
3. Sumy i średnie dla: kroków, kalorii zjedzonych, kalorii spalonych, godzin snu
4. Pole `days_with_data` = liczba dni mających przynajmniej jedno non-null pole

**Non-Goals:**
- Zmiana istniejącego endpointu dziennego
- Schedulery / automatyczne wysyłanie pliku
- Min/max (poza zakresem MVP)

## Decisions

### D1: Definicja tygodnia
**Wybór:** ISO week (Monday–Sunday), `ISOWeek.GetWeekOfYear` + `ISOWeek.GetYear` z `System.Globalization`

**Uzasadnienie:** Standard europejski/Polski. Obsługuje poprawnie tygodnie przekraczające granicę roku (np. 2024-W01 = 2023-12-30..2024-01-05).

### D2: Implementacja — delegacja do existing use case
**Wybór:** `GenerateWeeklyTrackingExportUseCase` wewnętrznie wywołuje `GenerateDailyTrackingExportUseCase` dla rozszerzonego zakresu (snapped do pełnych tygodni ISO), a następnie grupuje wyniki po `(IsoYear, IsoWeek)`.

**Uzasadnienie:** Brak duplikacji logiki pobierania danych. Prosty, testowalny punkt wejścia.

### D3: Liczenie średnich
**Wybór:** Średnie dzielone przez liczbę dni mających non-null dane dla danej metryki (nie przez 7).

**Uzasadnienie:** Unikamy rozcieńczania — jeśli w tygodniu brakuje 2 dni, średnie kroków nie są fałszywie zaniżone przez 0.

### D4: Snapping zakresu do pełnych tygodni
**Wybór:** `from` zaokrąglany w dół do poniedziałku, `to` zaokrąglany w górę do niedzieli.

**Uzasadnienie:** Zawsze zwracamy pełne tygodnie. `days_with_data` pozwala użytkownikowi odróżnić pełny od niepełnego tygodnia.

### D5: Format liczb w CSV
**Wybór:** Invariant culture, kroki jako liczby całkowite, kalorie F1 (1 miejsce po przecinku), sen F2 (2 miejsca).

### D6: Performance fix — eliminacja per-day HTTP calls w daily export
**Wybór:** Reorganizacja pobierania danych: jeden fetch workoutów (cache hit na global key), jeden fetch profil, BMR inline, sumowanie workout calories per dzień lokalnie. Brak fallback'u do live Fitatu API.

**Uzasadnienie:** Poprzednia implementacja `GenerateDailyTrackingExportUseCase` wywoływała `SuuntoGetDailySummaryUseCase` per dzień (→ osobny fetch workoutów per dzień, cache miss na każdy dzień = N HTTP calls), oraz fallback `GetLiveFitatuCaloriesAsync` per dzień (→ do N dodatkowych HTTP calls). Nowa implementacja pobiera: profil 1×, workouts 1× (z global cache key), activity+sleep batch (już batch), Fitatu z MonthDaySummary (już batch). Całkowita liczba HTTP calls: ~4 stałe (niezależnie od zakresu dni) zamiast ~2N+4 r egrowing z N.

## Risks / Trade-offs

1. **[Risk]** Tygodnie przekraczające granicę roku — `ISOWeek.GetYear` różni się od roku kalendarzowego.
   - **[Mitigation]** Używamy `ISOWeek.GetYear` jako `iso_year` — pola `week_start`/`week_end` jednoznacznie określają zakres.

2. **[Risk]** Niepełne tygodnie na brzegach zakresu (pierwszy/ostatni tydzień mogą mieć < 7 dni danych).
   - **[Mitigation]** `days_with_data` informuje użytkownika ile dni faktycznie miało dane.

## Architecture

```
GenerateWeeklyTrackingExportUseCase
  → GenerateDailyTrackingExportUseCase (delegate dla snapped range)
  → Grouping by ISOWeek
  → WeeklyTrackingEntry[]

WeeklyTrackingCsvBuilder
  → BuildCsv(IEnumerable<WeeklyTrackingEntry>) : string
```

### WeeklyTrackingEntry columns
| Field                 | Type      | Description                                  |
|-----------------------|-----------|----------------------------------------------|
| WeekStart             | string    | yyyy-MM-dd (poniedziałek)                    |
| WeekEnd               | string    | yyyy-MM-dd (niedziela)                       |
| IsoYear               | int       | ISO year (może różnić się od roku kal.)      |
| IsoWeek               | int       | ISO week number (1-53)                       |
| DaysWithData          | int       | Liczba dni z >=1 non-null polem              |
| TotalSteps            | int?      | Suma kroków                                  |
| AvgSteps              | double?   | Średnia kroków (per dzień z danymi)          |
| TotalCaloriesEaten    | decimal?  | Suma kalorii zjedzonych (Fitatu)             |
| AvgCaloriesEaten      | decimal?  | Średnia kalorii zjedzonych                   |
| TotalCaloriesBurned   | double?   | Suma kalorii spalonych (Suunto DailySummary) |
| AvgCaloriesBurned     | double?   | Średnia kalorii spalonych                    |
| TotalSleepHours       | double?   | Suma godzin snu nocnego                      |
| AvgSleepHours         | double?   | Średnia godzin snu nocnego                   |
