## Why

Użytkownik potrzebuje tygodniowego przeglądu kondycji (kroki, kalorie, sen) bez ręcznego sumowania wartości z dziennego CSV. Obecny endpoint `/api/tracking/export` zwraca dane dzienne — brak agregacji tygodniowej.

## What Changes

- Nowy use case `GenerateWeeklyTrackingExportUseCase` w `Application/Tracking/`
- Nowy record `WeeklyTrackingEntry` z polami agregatów (sumy + średnie)
- Nowy builder `WeeklyTrackingCsvBuilder`
- Nowy endpoint `GET /api/tracking/export-weekly` (format csv|json)
- Testy jednostkowe: agregacja ISO-tygodni + builder CSV

## Capabilities

### New Capabilities
- `tracking-weekly-export`: Tygodniowy CSV/JSON raport metryk zdrowotnych agregowanych po tygodniach ISO (Mon–Sun)

### Modified Capabilities
- `tracking-export` (daily) — bez zmian, istniejące endpointy nienaruszone

## Impact

- Nowe pliki: `WeeklyTrackingEntry.cs`, `WeeklyTrackingCsvBuilder.cs`, `GenerateWeeklyTrackingExportUseCase.cs`
- Zmiany w `Program.cs`: rejestracja use case + endpoint
- Nowe testy w `BodyStack.Server.Tests/Application/Tracking/`
- Zero zmian w istniejących klasach (only additions)
