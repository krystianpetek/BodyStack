## 1. Setup and Core Infrastructure

- [ ] 1.1 Utworzyć interface IReactiveBackgroundTaskQueue<T> z właściwością IObservable<T> TaskStream
- [ ] 1.2 Zaimplementować ReactiveBackgroundTaskQueue<T> z ReplaySubject<T>(bufferSize: 1)
- [ ] 1.3 Dodać metodę QueueTask(T task) do publikowania zadań
- [ ] 1.4 Utworzyć extension methods dla RX operators (RetryWithBackoff, CircuitBreaker)
- [ ] 1.5 Dodać feature flag UseReactiveQueue w appsettings.json

## 2. Refactor FitatuMonthRecalculationWorker

- [ ] 2.1 Przepisać FitatuMonthRecalculationWorker na użycie RX.NET
- [ ] 2.2 Zamienić while loop na subscription do _queue.TaskStream
- [ ] 2.3 Dodać CompositeDisposable dla subskrypcji
- [ ] 2.4 Zaimplementować Dispose pattern w workerze
- [ ] 2.5 Dodać Sequential processing używając Concat operatora

## 3. Retry Policies Implementation

- [ ] 3.1 Zaimplementować RetryWithBackoff operator (exponential: 1s, 2s, 4s)
- [ ] 3.2 Zaimplementować error classification (Transient vs NonTransient)
- [ ] 3.3 Dodać konfigurację MaxRetryAttempts (default: 3)
- [ ] 3.4 Zaimplementować ITransientException interface dla custom exceptions
- [ ] 3.5 Dodać logging dla każdego retry attempt

## 4. Circuit Breaker Implementation

- [ ] 4.1 Zaimplementować CircuitBreaker class z 3 stanami (Closed, Open, HalfOpen)
- [ ] 4.2 Dodać konfigurację: FailureThreshold (5), TimeoutDuration (1 minute)
- [ ] 4.3 Zaimplementować CircuitBreakerOpenException
- [ ] 4.4 Dodać probe request dla HalfOpen state
- [ ] 4.5 Zaimplementować reset failure counter po success

## 5. Progress Streaming

- [ ] 5.1 Utworzyć record ProgressUpdate (Current, Total, Percentage, Message, Timestamp)
- [ ] 5.2 Zaimplementować IObservable<ProgressUpdate> w procesie przetwarzania
- [ ] 5.3 Zintegrować progress observable z FitatuMonthHub (SignalR)
- [ ] 5.4 Dodać throttling dla progress events (Sample operator, 100ms)
- [ ] 5.5 Zaimplementować multicast progress (Publish + RefCount)

## 6. Error Handling and Logging

- [ ] 6.1 Dodać global error handler w streamie (Catch operator)
- [ ] 6.2 Zaimplementować logging dla każdego operatora (Do operator)
- [ ] 6.3 Dodać structured logging z correlation ID dla tasków
- [ ] 6.4 Zaimplementować dead letter queue (opcjonalnie) dla failed tasks
- [ ] 6.5 Dodać metrics: tasks processed, tasks failed, retry count

## 7. Scope Management

- [ ] 7.1 Zaimplementować scope per task (CreateScope per observable)
- [ ] 7.2 Dodać Dispose pattern dla scope w SelectMany
- [ ] 7.3 Upewnić się że DbContext jest disposed po każdym tasku
- [ ] 7.4 Zaimplementować ITaskProcessor<T> interface dla procesowania w scope

## 8. Cancellation Support

- [ ] 8.1 Zaimplementować cancellation token propagation przez RX
- [ ] 8.2 Dodać TakeUntil(CancellationToken observable) dla graceful shutdown
- [ ] 8.3 Zaimplementować timeout dla task processing (np. 5 minut)
- [ ] 8.4 Dodać logging dla cancelled tasks

## 9. Backwards Compatibility

- [ ] 9.1 Zachować stary BackgroundTaskQueue<T> jako fallback
- [ ] 9.2 Dodać factory pattern do wyboru implementacji (na podstawie feature flag)
- [ ] 9.3 Upewnić się że IBackgroundTaskQueue interface jest wspierany przez obie implementacje
- [ ] 9.4 Dodać deprecation warning dla starej implementacji

## 10. Unit Tests - Core Components

- [ ] 10.1 Napisać testy dla ReactiveBackgroundTaskQueue<T>
- [ ] 10.2 Napisać testy dla RetryWithBackoff operatora
- [ ] 10.3 Napisać testy dla CircuitBreaker (wszystkie 3 stany)
- [ ] 10.4 Napisać testy dla error classification
- [ ] 10.5 Napisać testy dla progress throttling

## 11. Unit Tests - Worker

- [ ] 11.1 Napisać testy dla FitatuMonthRecalculationWorker z RX
- [ ] 11.2 Napisać testy dla sequential processing
- [ ] 11.3 Napisać testy dla cancellation handling
- [ ] 11.4 Napisać testy dla scope management
- [ ] 11.5 Napisać testy dla disposal pattern

## 12. Unit Tests - Error Scenarios

- [ ] 12.1 Napisać testy dla retry logic (transient errors)
- [ ] 12.2 Napisać testy dla circuit breaker (failure threshold)
- [ ] 12.3 Napisać testy dla non-transient errors (no retry)
- [ ] 12.4 Napisać testy dla error handling w progress stream
- [ ] 12.5 Napisać testy dla timeout handling

## 13. Integration Tests

- [ ] 13.1 Napisać end-to-end test dla task queuing + processing
- [ ] 13.2 Napisać test dla retry + circuit breaker w praktyce
- [ ] 13.3 Napisać test dla progress streaming do SignalR
- [ ] 13.4 Napisać test dla worker restart (ReplaySubject buffer)
- [ ] 13.5 Napisać test dla graceful shutdown

## 14. Performance Tests

- [ ] 14.1 Przeprowadzić benchmark: RX vs Channel (1000 tasks)
- [ ] 14.2 Zmierzyć memory usage dla long-running worker
- [ ] 14.3 Przetestować throughput (tasks per second)
- [ ] 14.4 Przetestować latency (time to process task)
- [ ] 14.5 Porównać wyniki i zapisać w dokumentacji

## 15. Manual Testing

- [ ] 15.1 Przetestować Fitatu month recalculation w środowisku dev
- [ ] 15.2 Przetestować retry logic (symulacja network errors)
- [ ] 15.3 Przetestować circuit breaker (forced failures)
- [ ] 15.4 Przetestować progress streaming w UI
- [ ] 15.5 Przetestować graceful shutdown (Ctrl+C podczas przetwarzania)
- [ ] 15.6 Przetestować feature flag (przełączanie old vs new)

## 16. Documentation

- [ ] 16.1 Dodać XML comments do wszystkich publicznych interfejsów
- [ ] 16.2 Utworzyć dokumentację "RX Background Processing" w docs/
- [ ] 16.3 Dodać diagram architektury (queue -> worker -> retry -> circuit breaker)
- [ ] 16.4 Utworzyć migration guide (old -> new implementation)
- [ ] 16.5 Zaktualizować README.md o nowe możliwości

## 17. Feature Flag and Rollback

- [ ] 17.1 Dodać UseReactiveQueue do appsettings.json (default: false)
- [ ] 17.2 Przetestować przełączanie flagi w runtime (configuration reload)
- [ ] 17.3 Upewnić się że rollback działa (zmiana na false)
- [ ] 17.4 Przygotować runbook dla rollback w produkcji
- [ ] 17.5 Dodać monitoring dla obu implementacji (porównanie)

## 18. Cleanup and Removal

- [ ] 17.1 Upewnić się że nowa implementacja działa stabilnie przez 1-2 tygodnie
- [ ] 17.2 Usunąć stary BackgroundTaskQueue<T> kod
- [ ] 17.3 Usunąć feature flag UseReactiveQueue
- [ ] 17.4 Zaktualizować testy (usunąć testy dla starej implementacji)
- [ ] 17.5 Zarchiwizować migration guide
