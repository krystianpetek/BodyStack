## ADDED Requirements

### Requirement: Progress Events Observable
System SHALL expose progress updates as IObservable<ProgressUpdate>.

#### Scenario: Task reports progress
- **WHEN** task processing generates progress update (e.g., 5 of 31 days processed)
- **THEN** progress event is published to observable stream
- **AND** the event contains: current item, total items, percentage, message
- **AND** event is emitted in real-time during processing

#### Scenario: Multiple progress updates
- **WHEN** task processing generates multiple progress updates
- **THEN** each update is published as separate event
- **AND** events are ordered chronologically
- **AND** no updates are lost

#### Scenario: Progress completion
- **WHEN** task processing completes successfully
- **THEN** final progress event is emitted (100% complete)
- **AND** observable completes (OnCompleted)
- **AND** SignalR clients receive final update

### Requirement: SignalR Integration with RX
System SHALL integrate progress observable with SignalR hub.

#### Scenario: Client subscribes to progress
- **WHEN** client connects to SignalR hub for specific task
- **THEN** hub subscribes to progress observable
- **AND** progress events are forwarded to the client
- **AND** subscription is managed per-client

#### Scenario: Client disconnects
- **WHEN** client disconnects from SignalR hub
- **THEN** subscription to progress observable is disposed
- **AND** no more events are sent to disconnected client
- **AND** task continues processing for other clients

#### Scenario: Multiple clients for same task
- **WHEN** multiple clients subscribe to same task progress
- **THEN** each client receives independent stream of events
- **AND** events are multicasted (hot observable)
- **AND** all clients see the same progress

### Requirement: Progress Throttling
System SHALL throttle progress events to prevent SignalR overload.

#### Scenario: Rapid progress updates
- **WHEN** task generates progress updates faster than 10 per second
- **THEN** updates are throttled using Sample operator (max 1 per 100ms)
- **AND** client receives subset of updates (e.g., every 10% instead of every item)
- **AND** final 100% update is always sent

#### Scenario: Slow progress updates
- **WHEN** task generates progress updates slowly (less than 10 per second)
- **THEN** no throttling is applied
- **AND** all updates are sent to client

### Requirement: Progress Error Handling
System SHALL handle errors in progress streaming gracefully.

#### Scenario: Error during progress reporting
- **WHEN** error occurs while generating progress update
- **THEN** error is logged
- **AND** task processing continues
- **AND** client receives error message via SignalR

#### Scenario: Observable error
- **WHEN** progress observable throws exception
- **THEN** error is caught by Catch operator
- **AND** SignalR client is notified of error
- **AND** task processing may continue or stop depending on error type

### Requirement: Progress Recovery
System SHALL support progress recovery after reconnection.

#### Scenario: Client reconnects during processing
- **WHEN** client disconnects and reconnects while task is running
- **THEN** client receives current progress immediately
- **AND** continues receiving updates until completion
- **AND** no progress updates are lost during disconnection

#### Scenario: Client connects after completion
- **WHEN** client connects after task has completed
- **THEN** client receives final progress (100%)
- **AND** receives completion status
- **AND** no attempt to subscribe to completed observable
