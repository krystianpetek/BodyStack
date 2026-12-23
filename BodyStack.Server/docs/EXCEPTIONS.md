# Errors

Expected failures are subclasses of `DomainException` (in `Domain/Exceptions`), each with a stable `ErrorCode`. `ApiErrorHandler` is the only place that turns an exception into a response. It answers with [problem details](https://www.rfc-editor.org/rfc/rfc9457) and a `code`, and keeps the exception message in the log.

```json
{ "status": 409, "code": "month_incomplete", "missingDays": ["2025-05-12"] }
```

| Status | `code` | Meaning |
| --- | --- | --- |
| 400 | `connection_rejected` | The service did not accept the credentials |
| 400 | `gpx_unreadable` | The file is not valid GPX, or has a document type definition or too many levels |
| 400 | `gpx_without_heights` | Too few points of the route have a height |
| 400 | `gpx_wrong_length` | The route is shorter than 1 km or longer than 200 km |
| 400 | `invalid_csrf_token` | The `X-XSRF-TOKEN` header is missing or out of date |
| 400 | `invalid_request` | The request itself is wrong |
| 400 | `weights_other_unit` | The file says that its weights are not in kilograms |
| 400 | `weights_unreadable` | No line of the file has a date and a weight |
| 401 | | Nobody is signed in. Never used for problems with a connected service |
| 403 | `demo_read_only` | Visitors of the demo cannot change this |
| 404 | `race_not_found` | The account has no such race |
| 409 | `connection_missing` | The account is not connected to `service` |
| 409 | `connection_expired` | `service` no longer accepts the account's tokens; connect again |
| 409 | `month_incomplete` | The month cannot be exported until `missingDays` are fetched |
| 409 | `too_many_races` | The account has 30 races already |
| 413 | `gpx_too_large` | The GPX file is larger than 10 MB or has more than 200,000 points |
| 413 | `invalid_request` | The request is larger than 64 KB, or a file with weights than 256 KB |
| 429 | `too_many_requests` | This address asked for too much in a short time, or too many checks and race plans are waiting already |
| 429 | `too_many_attempts` | Too many sign-in attempts. Says nothing about whether the account exists |
| 429 | `service_busy` | intervals.icu asked the app to wait |
| 429 | `exports_busy` | Too many exports are waiting already |
| 429 | `recalculation_running` | Demo: this visitor's previous recalculation is still running |
| 429 | `recalculation_limit` | Demo: this visitor started too many recalculations in a short time |
| 429 | `demo_busy` | Demo: one address, or all visitors together, started too many recalculations |
| 500 | `unexpected` | Anything else; see the log |
| 502 | `service_unavailable` | The service is down, too slow or answers nonsense. A day never answers with this: it names the source in `updates.failed` and shows the rest |

Every 429 also sends a `Retry-After` header in seconds.
