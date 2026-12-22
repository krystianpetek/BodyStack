## Context

### Current Architecture
BodyStack używa `BackgroundTaskQueue<T>` opartego na `Channel<T>` z `System.Threading.Channels`. Worker (`FitatuMonthRecalculationWorker`) działa jako `BackgroundService`, który w pętli odbiera zadania z kanału i przetwarza je. System działa poprawnie, ale:
- Kod jest imperatywny (while loop, try-catch)
- Retry logic wymaga ręcznego kodu
- Brak deklaratywnych możliwości composability
- Trudno implementować zaawansowane patterny (circuit breaker, backoff)

### Problem
- Boilerplate kod dla error handling i retry
- Brak deklaratywnych operators (jak w LINQ)
- Trudne testowanie (imperatywny kod z pętlami)
- Brak łatwej obsługi błędów w strumieniu

### Constraints
- RX.NET już jest w projekcie (z poprzedniej zmiany)
- Worker musi pozostać BackgroundService (ASP.NET Core pattern)
- Nie można zmienić public API (IBackgroundTaskQueue może się zmienić internal)
- Musi być backwards compatible z istniejącymi zadaniami

### Stakeholders
- Developers (łatwiejsze utrzymanie kodu)
- System administrators (lepsza obsługa błędów)
- Users (bardziej niezawodne przetwarzanie)

## Goals / Non-Goals

**Goals:**
1. Refaktoryzacja BackgroundTaskQueue na RX.NET Subject<T>
2. Deklaratywne retry policies z RX operators (Retry, Delay)
3. Circuit breaker pattern dla ochrony przed kaskadowymi błędami
4. Better error handling - errors jako część strumienia, nie wyjątki
5. Progress reporting przez SignalR z RX streams
6. Łatwiejsze testowanie (observables są łatwiejsze do mockowania)

**Non-Goals:**
1. Zmiana koncepcji - wciąż queue + worker pattern
2. Distributed queue (pozostaje in-memory)
3. Persistent tasks (pozostaje volatile)
4. Zmiana frontendu
5. Dodawanie nowych funkcjonalności biznesowych (tylko refactor)

## Decisions

### Decision 1: Keep BackgroundService Pattern
**Rationale**: Worker musi być BackgroundService aby ASP.NET Core go zarządzał (start/stop). RX.NET jest wewnątrz workera.

**Implementation**:
```csharp
public class FitatuMonthRecalculationWorker : BackgroundService
{
    private readonly IBackgroundTaskQueue<FitatuMonthRecalculationRequest> _queue;
    private readonly ILogger<FitatuMonthRecalculationWorker> _logger;
    private readonly CompositeDisposable _disposables = new();
    
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _queue.TaskStream
            .SelectMany(ProcessTask)
            .Retry(3)
            .Catch((Exception ex) => {
                _logger.LogError(ex, "Task processing failed");
                return Observable.Empty<Unit>();
            })
            .Subscribe(_disposables);
            
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
```

**Alternative Considered**:
- RX.NET jako scheduler zamiast BackgroundService (zbyt skomplikowane)
- Channel<T> zostaje, tylko wrapper na RX (dodaje złożoność bez wartości)

**Trade-off**: BackgroundService pozostaje, ale wewnątrz używa RX dla przetwarzania.

### Decision 2: Replace Channel<T> with ReplaySubject<T>
**Rationale**: ReplaySubject zachowuje ostatnie N zadań (np. 1), co pozwala na retry i recovery po crashu.

**Implementation**:
```csharp
public class ReactiveBackgroundTaskQueue<T> : IBackgroundTaskQueue<T>
{
    private readonly ReplaySubject<T> _subject = new(bufferSize: 1);
    
    public IObservable<T> TaskStream => _subject.AsObservable();
    
    public void QueueTask(T task)
    {
        _subject.OnNext(task);
    }
}
```

**Alternative Considered**:
- Subject<T> zwykły (gubimy zadania jeśli worker nie jest jeszcze gotowy)
- BehaviorSubject<T> (tylko ostatnia wartość, nie bufforuje)
- Channel<T> zostaje (nie daje benefitów RX)

**Trade-off**: ReplaySubject(1) daje "at-least-once" semantics dla ostatniego zadania.

### Decision 3: Retry Policy with Exponential Backoff
**Rationale**: Transient failures powinny być retry'owane z backoff aby nie przeciążać systemu.

**Implementation**:
```csharp
source
    .SelectMany(task => Process(task)
        .RetryWhen(errors => errors
            .Zip(Observable.Range(1, 3), (error, attempt) => new { error, attempt })
            .Select(x => TimeSpan.FromSeconds(Math.Pow(2, x.attempt)))
            .Select(delay => Observable.Timer(delay))
            .Concat()))
    .Subscribe();
```

**Alternative Considered**:
- Stały retry (3x natychmiast) - może przeciążać przy transient errors
- Polly library (dobra alternatywa, ale RX ma to wbudowane)
- Brak retry (zbyt radykalne, jeden błąd kończy worker)

**Trade-off**: Exponential backoff jest bardziej przyjazny dla systemów zewnętrznych.

### Decision 4: Circuit Breaker Pattern
**Rationale**: Jeśli zadania failują wielokrotnie, prawdopodobnie jest problem z zewnętrznym systemem. Circuit breaker zapobiega "thundering herd".

**Implementation**:
```csharp
public class CircuitBreaker
{
    private int _failureCount = 0;
    private const int Threshold = 5;
    private DateTime? _lastFailureTime;
    private readonly TimeSpan _timeout = TimeSpan.FromMinutes(1);
    
    public IObservable<T> Protect<T>(IObservable<T> source)
    {
        if (_failureCount >= Threshold && DateTime.Now - _lastFailureTime < _timeout)
        {
            return Observable.Throw<T>(new CircuitBreakerOpenException());
        }
        
        return source.Do(
            _ => { _failureCount = 0; },
            ex => {
                _failureCount++;
                _lastFailureTime = DateTime.Now;
            });
    }
}
```

**Alternative Considered**:
- Brak circuit breaker (ryzyko przeciążenia)
- Polly CircuitBreaker (external dependency)

**Trade-off**: Prosty własny circuit breaker wystarczy dla tego use case'u.

### Decision 5: Progress Streaming via RX
**Rationale**: Zamiast manualnego wysyłania progress przez SignalR, używamy RX do streamowania progress events.

**Implementation**:
```csharp
public IObservable<ProgressUpdate> ProcessWithProgress(FitatuMonthRecalculationRequest request)
{
    return Observable.Create<ProgressUpdate>(async (observer, ct) =>
    {
        var days = await GetDaysForMonth(request.YearMonth);
        var totalDays = days.Count;
        
        for (int i = 0; i < days.Count; i++)
        {
            await ProcessDay(days[i], ct);
            observer.OnNext(new ProgressUpdate(i + 1, totalDays, days[i]));
        }
        
        observer.OnCompleted();
    });
}
```

**Alternative Considered**:
- IProgress<T> (wbudowane w .NET, ale mniej elastyczne)
- Manual SignalR calls (więcej kodu, trudniejsze testowanie)

**Trade-off**: RX daje composability (można łączyć z retry, throttle, etc.).

### Decision 6: Scoped Lifetime for Processing Context
**Rationale**: Każde zadanie może wymagać nowego DbContext, HttpClient, etc. Scope per task.

**Implementation**:
```csharp
source
    .Select(task => Observable.FromAsync(async ct =>
    {
        using var scope = _serviceProvider.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<ITaskProcessor<T>>();
        return await processor.ProcessAsync(task, ct);
    }))
    .Concat() // Process sequentially
    .Subscribe();
```

**Alternative Considered**:
- Singleton processor (problemy z DbContext lifecycle)
- Transient processor (zbyt wiele instancji)

**Trade-off**: Scope per task jest bezpieczne i poprawne architektonicznie.

## Risks / Trade-offs

### Risk 1: Debugging Complexity
**Risk**: Stack traces w RX mogą być trudne do debugowania (async, lambdas, operators).
**Mitigation**:
- Dobre logowanie w każdym operatorze
- Użyj `.Do()` operatora dla logging side-effects
- Testy jednostkowe dla każdego operatora
- Rozważ użycie `Observable.FromAsync` zamiast zagnieżdżonych `SelectMany`

### Risk 2: Performance Overhead
**Risk**: RX może wprowadzić overhead w porównaniu do prostego Channel + while loop.
**Mitigation**:
- Przetestuj performance przed i po (benchmark)
- Jeśli RX jest wolniejszy o >10%, rozważ rollback
- Użyj `SubscribeOn`/`ObserveOn` z odpowiednim schedularem

### Risk 3: Memory Leaks from Long-Running Subscriptions
**Risk**: Worker działa przez cały czas życia aplikacji - subscription może wyciekać.
**Mitigation**:
- Użyj `CompositeDisposable` w workerze
- Dispose w `StopAsync`
- Monitoruj liczbę subskrypcji

### Risk 4: Complexity vs Value
**Risk**: Dla prostego queue + worker, RX może być overkill.
**Mitigation**:
- Zacznij od najprostszego use case'u (Fitatu recalculation)
- Jeśli zespół nie widzi wartości, nie rozszerzaj na inne
- Dokumentuj "dlaczego RX" w komentarzach

## Migration Plan

### Phase 1: Create Reactive Queue
1. Zaimplementuj `ReactiveBackgroundTaskQueue<T>`
2. Zachowaj stary `BackgroundTaskQueue<T>` dla backwards compatibility
3. Dodaj feature flag (appsettings.json: `UseReactiveQueue: true/false`)

### Phase 2: Refactor Worker
1. Przepisz `FitatuMonthRecalculationWorker` na RX
2. Dodaj retry logic i circuit breaker
3. Testuj w dev z feature flag enabled

### Phase 3: Progress Reporting
1. Zaimplementuj progress streaming przez RX
2. Zintegruj z SignalR
3. Test end-to-end flow

### Phase 4: Remove Old Implementation
1. Gdy nowe rozwiązanie działa stabilnie (1-2 tygodnie na prod)
2. Usuń stary `BackgroundTaskQueue<T>`
3. Usuń feature flag

### Rollback Strategy
- Feature flag pozwala na natychmiastowy rollback
- Wystarczy zmienić `UseReactiveQueue: false` w appsettings
- Stary kod pozostaje aż do pełnej migracji

## Open Questions

1. **Q**: Czy potrzebujemy parallel processing (wiele zadań jednocześnie) czy sequential wystarczy?
   **A**: Zacznijmy od sequential (Concat), można zmienić na parallel (Merge) w przyszłości.

2. **Q**: Jak obsługiwać zadania, które są queue'owane gdy worker nie działa (np. podczas startupu)?
   **A**: ReplaySubject(1) zachowa ostatnie zadanie, ale dla większej liczby rozważ buffer.

3. **Q**: Czy potrzebujemy dead letter queue dla zadań, które failują po wszystkich retry'ach?
   **A**: Na razie logujemy błąd i discard. W przyszłości można dodać DLQ.

4. **Q**: Jakie powinny być default wartości dla retry (ile prób, jaki backoff)?
   **A**: 3 próby, exponential backoff: 1s, 2s, 4s.

5. **Q**: Czy circuit breaker powinien być per-queue czy globalny dla wszystkich zadań?
   **A**: Per-queue (Fitatu queue ma swój CB, Suunto queue ma swój).
