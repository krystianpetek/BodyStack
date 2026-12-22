## ADDED Requirements

### Requirement: Reactive Task Queue
System SHALL implement task queue using RX.NET Subject<T> instead of Channel<T>.

#### Scenario: Task is queued and processed
- **WHEN** a task is queued via QueueTask()
- **THEN** the task is published to ReplaySubject<T>
- **AND** the worker receives the task via observable stream
- **AND** the task is processed asynchronously

#### Scenario: Multiple tasks queued
- **WHEN** multiple tasks are queued in quick succession
- **THEN** each task is published to the subject
- **AND** tasks are processed sequentially by default
- **AND** no tasks are lost (ReplaySubject buffer)

#### Scenario: Task processing with scope
- **WHEN** a task is being processed
- **THEN** a new service scope is created for the task
- **AND** dependencies (DbContext, etc.) are resolved from the scope
- **AND** the scope is disposed after task completion

### Requirement: ReplaySubject Buffer
System SHALL use ReplaySubject<T> with buffer size 1 to ensure at-least-once semantics.

#### Scenario: Worker starts after task is queued
- **WHEN** a task is queued before worker is ready
- **THEN** ReplaySubject buffers the last task
- **AND** when worker subscribes, it receives the buffered task
- **AND** the task is processed even though it was queued before subscription

#### Scenario: Worker restarts
- **WHEN** worker crashes and restarts
- **THEN** ReplaySubject retains the last queued task
- **AND** the task is re-processed after restart
- **AND** no manual recovery is needed

### Requirement: Sequential Processing
System SHALL process tasks sequentially by default (one at a time).

#### Scenario: Multiple tasks queued
- **WHEN** multiple tasks are in the queue
- **THEN** tasks are processed one by one
- **AND** next task starts only after previous completes
- **AND** tasks don't overlap in execution

#### Scenario: Long-running task
- **WHEN** a task takes a long time to process
- **THEN** subsequent tasks wait in the queue
- **AND** they are processed in order
- **AND** system remains responsive

### Requirement: Cancellation Support
System SHALL support cancellation of task processing via CancellationToken.

#### Scenario: Task cancellation requested
- **WHEN** CancellationToken is triggered (e.g., application shutdown)
- **THEN** current task processing is cancelled
- **AND** the task stream is completed gracefully
- **AND** resources are properly disposed

#### Scenario: Graceful shutdown
- **WHEN** application is shutting down
- **THEN** worker stops accepting new tasks
- **AND** current task is given time to complete (with timeout)
- **AND** unprocessed tasks remain in buffer for next startup
