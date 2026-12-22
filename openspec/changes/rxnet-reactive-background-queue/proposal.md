## Why

Obecny system background processing używa imperatywnego `BackgroundTaskQueue<T>` opartego na `Channel<T>`. Choć działa poprawnie, kod jest trudny w utrzymaniu, nie oferuje deklaratywnych możliwości composability, a obsługa błędów i retry wymaga dużo boilerplate'u. RX.NET umożliwi bardziej elastyczne, reaktywne podejście do kolejkowania zadań z lepszą obsługą błędów, retry policies i monitoringiem postępu.

## What Changes

- Refaktoryzacja istniejącego `BackgroundTaskQueue<T>` na reaktywne podejście z RX.NET
- Implementacja `ReactiveBackgroundTaskQueue<T>` opartego na `Subject<T>` zamiast `Channel<T>`
- Przepisanie `FitatuMonthRecalculationWorker` na reaktywny subscriber
- Dodanie deklaratywnych retry policies z RX operators (Retry, Delay, Timeout)
- Implementacja progress streaming przez SignalR z użyciem RX streams
- Dodanie circuit breaker pattern dla niezawodności
- Lepsze logowanie i monitoring zdarzeń w pipeline RX

## Capabilities

### New Capabilities

- `reactive-background-processing`: Reaktywne przetwarzanie zadań w tle z RX.NET
- `retry-policies-background`: Deklaratywne retry policies dla zadań background
- `progress-streaming-rx`: Strumieniowanie postępu przez RX do SignalR

### Modified Capabilities

- `background-task-queue`: Refaktoryzacja z Channel<T> na RX.NET (nie zmienia API publicznego)

## Impact

### Affected Code
- `BodyStack.Server/Infrastructure/Background/BackgroundTaskQueue.cs` - refactor na RX.NET
- `BodyStack.Server/Infrastructure/Background/IBackgroundTaskQueue.cs` - możliwe zmiany w interface
- `BodyStack.Server/Infrastructure/Background/FitatuMonthRecalculationWorker.cs` - przepisanie na RX
- `BodyStack.Server/Realtime/FitatuMonthHub.cs` - integracja z RX streams
- `BodyStack.Server/Program.cs` - rejestracja nowych komponentów RX

### APIs
- Brak zmian w publicznych endpointach HTTP API
- Internal changes w flow przetwarzania background tasks
- SignalR hub może mieć dodatkowe metody dla RX streams

### Dependencies
- `System.Reactive` (już dodane w poprzedniej zmianie)
- `Polly` (opcjonalnie) - alternatywna biblioteka do retry/circuit breaker

### Systems
- Background Processing - pełna refactor na RX.NET
- SignalR - integracja z RX dla live updates
- Logging/Monitoring - wzbogacony o RX operators

### Testing
- Refactor istniejących testów dla BackgroundTaskQueue
- Nowe testy dla RX operators (retry, timeout, circuit breaker)
- Testy integracyjne dla end-to-end flow
- Testy wydajnościowe (porównanie Channel vs RX)

### Breaking Changes
- **BREAKING**: Internal API BackgroundTaskQueue może ulec zmianie (interface)
- **BREAKING**: Kontrakty wewnętrzne w workers mogą się zmienić
- Nie ma breaking changes w publicznym HTTP API
