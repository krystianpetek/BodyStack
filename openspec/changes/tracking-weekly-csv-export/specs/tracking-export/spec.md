## MODIFIED Requirements (tracking-export capability)

### Requirement: Weekly aggregated CSV/JSON export
The system SHALL provide weekly aggregated tracking metrics grouped by ISO week (Monday–Sunday).

#### Scenario: Request weekly CSV
- **WHEN** client calls `GET /api/tracking/export-weekly?from=2025-04-01&to=2025-04-28&format=csv` with `sttauthorization` header
- **THEN** response Content-Type is `text/csv`
- **AND** first line is: `week_start,week_end,iso_year,iso_week,days_with_data,total_steps,avg_steps,total_calories_eaten,avg_calories_eaten,total_calories_burned,avg_calories_burned,total_sleep_hours,avg_sleep_hours`
- **AND** one row per ISO week covered by the date range

#### Scenario: Request weekly JSON
- **WHEN** client calls `GET /api/tracking/export-weekly?from=2025-04-01&to=2025-04-28` (no format or format!=csv) with `sttauthorization` header
- **THEN** response is JSON array of weekly objects with the same fields

#### Scenario: Default date range
- **WHEN** client calls `GET /api/tracking/export-weekly` without from/to params
- **THEN** from defaults to start of week 8 weeks ago (Monday)
- **AND** to defaults to end of current week (Sunday)

#### Scenario: Week with partial data
- **WHEN** a week has data only for some days (e.g. only 3 days have steps)
- **THEN** `days_with_data` reflects the actual count of days with >=1 non-null field
- **AND** averages are computed using only days that have the specific metric (not divided by 7)

#### Scenario: ISO week crossing year boundary
- **WHEN** a week spans two calendar years (e.g. 2024-12-30..2025-01-05, which is 2025-W01)
- **THEN** `iso_year` = 2025 (ISO year of the week)
- **AND** `iso_week` = 1
- **AND** `week_start` = "2024-12-30", `week_end` = "2025-01-05"
- **AND** the row appears exactly once

#### Scenario: Missing sttauthorization header
- **WHEN** client calls `GET /api/tracking/export-weekly` without `sttauthorization` header
- **THEN** response is 401 Unauthorized

#### Scenario: Empty date range
- **WHEN** from > to
- **THEN** response is empty array (JSON) or CSV header only
