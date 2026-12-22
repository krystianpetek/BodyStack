## ADDED Requirements

### Requirement: Daily report is generated for previous day
The system SHALL generate a daily health report containing metrics from the previous calendar day.

#### Scenario: Generate report for complete day
- **WHEN** system runs daily report generation for date YYYY-MM-DD
- **THEN** report contains data from date (YYYY-MM-DD - 1 day)
- **AND** includes: burned calories, eaten calories, night sleep, steps

### Requirement: Report includes burned calories from Suunto
The system SHALL include total calories burned from Suunto workouts in the daily report.

#### Scenario: User has workouts on previous day
- **WHEN** user performed workouts on previous day
- **THEN** report shows total calories burned from all workouts
- **AND** format: "🔥 Spalone kalorie: {calories} kcal"

#### Scenario: User has no workouts on previous day
- **WHEN** user performed no workouts on previous day
- **THEN** report shows "🔥 Spalone kalorie: 0 kcal"

### Requirement: Report includes eaten calories from Fitatu
The system SHALL include total calories consumed from Fitatu in the daily report.

#### Scenario: User has meal data for previous day
- **WHEN** user has logged meals in Fitatu for previous day
- **THEN** report shows total calories consumed
- **AND** format: "🍽️ Zjedzone kalorie: {calories} kcal"

#### Scenario: User has no meal data for previous day
- **WHEN** user has not logged meals in Fitatu for previous day
- **THEN** report shows "🍽️ Zjedzone kalorie: brak danych"

### Requirement: Report includes night sleep from Suunto
The system SHALL include total night sleep duration (excluding naps) from Suunto in the daily report.

#### Scenario: User has night sleep data
- **WHEN** user has night sleep recorded in Suunto for previous night
- **THEN** report shows total night sleep duration in hours and minutes
- **AND** format: "😴 Sen nocny: {hours}h {minutes}min"

#### Scenario: User has no sleep data
- **WHEN** user has no sleep data in Suunto for previous night
- **THEN** report shows "😴 Sen nocny: brak danych"

### Requirement: Report includes step count from Suunto
The system SHALL include total step count from Suunto daily activity in the daily report.

#### Scenario: User has step data
- **WHEN** user has step count recorded in Suunto for previous day
- **THEN** report shows total steps
- **AND** format: "👣 Kroki: {steps}"

#### Scenario: User has no step data
- **WHEN** user has no step data in Suunto for previous day
- **THEN** report shows "👣 Kroki: brak danych"

### Requirement: Report is sent at configured time
The system SHALL send the daily report at 10:00 UTC every day.

#### Scenario: Report sent successfully
- **WHEN** system time reaches 10:00 UTC
- **AND** user has enabled notifications
- **AND** user has registered chat_id
- **THEN** report is sent to user's Telegram

#### Scenario: Report skipped for disabled notifications
- **WHEN** system time reaches 10:00 UTC
- **AND** user has disabled notifications
- **THEN** report is NOT sent to user

### Requirement: User can send test report
The system SHALL allow users to request a test report that shows current data.

#### Scenario: User requests test report
- **WHEN** authenticated user calls POST /api/telegram/test-report
- **AND** user has registered chat_id
- **THEN** system sends current day's report immediately
- **AND** returns 200 OK

#### Scenario: User requests test report without registration
- **WHEN** authenticated user calls POST /api/telegram/test-report
- **AND** user has no registered chat_id
- **THEN** system returns 400 Bad Request with error message
