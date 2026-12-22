## ADDED Requirements

### Requirement: Retry with Exponential Backoff
System SHALL retry failed tasks with exponential backoff strategy.

#### Scenario: Transient failure
- **WHEN** a task fails with transient error (network, timeout)
- **THEN** the task is retried after 1 second
- **AND** if it fails again, retry after 2 seconds
- **AND** if it fails again, retry after 4 seconds
- **AND** after 3 retries, the task is considered permanently failed

#### Scenario: Non-transient failure
- **WHEN** a task fails with non-transient error (invalid data, auth error)
- **THEN** no retry is attempted
- **AND** the error is logged immediately
- **AND** the task is discarded

#### Scenario: Success after retry
- **WHEN** a task fails on first attempt but succeeds on retry
- **THEN** the retry mechanism continues processing
- **AND** no error is logged (only warning)
- **AND** the task is marked as completed

### Requirement: Retry Count Configuration
System SHALL allow configuration of maximum retry attempts.

#### Scenario: Configurable retry count
- **WHEN** MaxRetryAttempts is set to 5 in configuration
- **THEN** failed tasks are retried up to 5 times
- **AND** backoff follows exponential pattern: 1s, 2s, 4s, 8s, 16s

#### Scenario: Zero retries
- **WHEN** MaxRetryAttempts is set to 0
- **THEN** no retries are attempted
- **AND** first failure marks task as permanently failed

### Requirement: Circuit Breaker Pattern
System SHALL implement circuit breaker to prevent cascading failures.

#### Scenario: Circuit breaker closed (normal operation)
- **WHEN** failure rate is below threshold (e.g., < 5 failures in 1 minute)
- **THEN** circuit breaker remains closed
- **AND** tasks are processed normally
- **AND** retry logic is active

#### Scenario: Circuit breaker opens
- **WHEN** failure count reaches threshold (5 failures) within time window
- **THEN** circuit breaker opens
- **AND** new tasks are rejected immediately (CircuitBreakerOpenException)
- **AND** no attempt to process tasks is made

#### Scenario: Circuit breaker half-open
- **WHEN** circuit breaker has been open for timeout period (e.g., 1 minute)
- **THEN** circuit breaker transitions to half-open
- **AND** next task is allowed through as "probe"
- **AND** if it succeeds, circuit closes; if it fails, circuit opens again

#### Scenario: Recovery after circuit breaker
- **WHEN** circuit breaker is half-open and probe task succeeds
- **THEN** circuit breaker closes
- **AND** normal processing resumes
- **AND** failure counter is reset

### Requirement: Error Classification
System SHALL classify errors to determine if retry should be attempted.

#### Scenario: Transient error detection
- **WHEN** HttpRequestException, TimeoutException, or IOException occurs
- **THEN** error is classified as transient
- **AND** retry is attempted

#### Scenario: Non-transient error detection
- **WHEN** ArgumentException, InvalidOperationException, or AuthException occurs
- **THEN** error is classified as non-transient
- **AND** no retry is attempted

#### Scenario: Custom error classification
- **WHEN** custom exception implements ITransientException interface
- **THEN** classification uses the interface
- **AND** retry decision is based on IsTransient property
