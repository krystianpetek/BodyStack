## 1. Application - Domain models

- [x] 1.1 Add WeeklyTrackingEntry record (Application/Tracking/WeeklyTrackingEntry.cs)
- [x] 1.2 Add WeeklyTrackingCsvBuilder (Application/Tracking/WeeklyTrackingCsvBuilder.cs)

## 2. Application - Use Case

- [x] 2.1 Add GenerateWeeklyTrackingExportUseCase (Application/Tracking/GenerateWeeklyTrackingExportUseCase.cs)
  - [x] 2.1.1 Snap from/to to ISO week boundaries (Monday/Sunday)
  - [x] 2.1.2 Delegate to GenerateDailyTrackingExportUseCase for full snapped range
  - [x] 2.1.3 Group daily entries by (IsoYear, IsoWeek)
  - [x] 2.1.4 Compute sums and averages per week
  - [x] 2.1.5 Build WeeklyTrackingEntry list sorted by week_start

## 3. API

- [x] 3.1 Register GenerateWeeklyTrackingExportUseCase in Program.cs
- [x] 3.2 Add GET /api/tracking/export-weekly endpoint in Program.cs
  - [x] 3.2.1 Validate sttauthorization header
  - [x] 3.2.2 Parse from/to query params (default: last 8 weeks snapped to ISO boundaries)
  - [x] 3.2.3 Return CSV (text/csv) or JSON depending on format param
  - [x] 3.2.4 Add DailyTrackingResponse equivalent for weekly JSON

## 4. Tests

- [x] 4.1 GenerateWeeklyTrackingExportUseCaseTests
  - [x] 4.1.1 ISO week grouping correctness (including year boundary 2024/2025)
  - [x] 4.1.2 Sums computed correctly
  - [x] 4.1.3 Averages use days_with_data (not 7)
  - [x] 4.1.4 days_with_data counts only days with >=1 non-null field
  - [x] 4.1.5 Empty range returns empty list
- [x] 4.2 WeeklyTrackingCsvBuilderTests
  - [x] 4.2.1 CSV header matches expected columns
  - [x] 4.2.2 Null fields produce empty cells
  - [x] 4.2.3 Number formatting (invariant culture)
  - [x] 4.2.4 Multiple rows ordered by week_start

## 5. Performance fix — eliminate per-day HTTP calls

- [x] 5.1 Refactor SuuntoGetWorkoutsUseCase
  - [x] 5.1.1 Change cache key from `suunto.workouts.{hash}.{from}.{to}` to `suunto.workouts.all.{hash}`
  - [x] 5.1.2 Cache stores IReadOnlyList<SuuntoWorkout> (not SuuntoWorkoutsResponse)
  - [x] 5.1.3 Filter from/to locally after cache hit
  - [x] 5.1.4 Add ExecuteAllAsync() method for callers that need unfiltered list
  - [x] 5.1.5 Make FilterByDateRange internal static for testing
  - [x] 5.1.6 Add InternalsVisibleTo("BodyStack.Server.Tests") in AssemblyInfo.cs
- [x] 5.2 Refactor GenerateDailyTrackingExportUseCase
  - [x] 5.2.1 Remove SuuntoGetDailySummaryUseCase, IFitatuClient, FitatuDayPlanTotalsCalculator dependencies
  - [x] 5.2.2 Add BmrCalculator, SuuntoGetWorkoutsUseCase dependencies
  - [x] 5.2.3 Fetch profile 1× and compute BMR inline
  - [x] 5.2.4 Fetch workouts 1× via ExecuteAllAsync (global cache = 1 HTTP call)
  - [x] 5.2.5 Compute burned = bmrPerDay + activityEnergy + workoutCaloriesForDay in loop
  - [x] 5.2.6 Remove GetLiveFitatuCaloriesAsync — no fallback, calories = null when missing
  - [x] 5.2.7 Log warning with count of missing Fitatu days
- [x] 5.3 Program.cs DI — no changes needed (BmrCalculator already registered, SuuntoGetWorkoutsUseCase already registered)
- [x] 5.4 Tests
  - [x] 5.4.1 SuuntoGetWorkoutsUseCaseFilterTests — FilterByDateRange correctness (7 tests)
  - [x] 5.4.2 DailyTrackingExportCalculationTests — burned formula, null calories without fallback (10 tests)
- [x] 5.5 Update openspec docs (design.md D6, this tasks file)
