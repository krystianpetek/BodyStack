# Errors

Expected failures are subclasses of `DomainException` (in `Domain/Exceptions`), each with a stable `ErrorCode`. `ApiErrorHandler` is the only place that turns an exception into a response. It answers with [problem details](https://www.rfc-editor.org/rfc/rfc9457) and a `code`, and keeps the exception message in the log.

```json
{ "status": 409, "code": "month_incomplete", "missingDays": ["2025-05-12"] }
```

| Status | `code` | Meaning |
| --- | --- | --- |
| 400 | `connection_rejected` | The service did not accept the credentials |
| 400 | `invalid_csrf_token` | The `X-XSRF-TOKEN` header is missing or out of date |
| 400 | `invalid_request` | The request itself is wrong |
| 401 | | Nobody is signed in. Never used for problems with Fitatu or Suunto |
| 409 | `connection_missing` | The account is not connected to `service` |
| 409 | `connection_expired` | `service` no longer accepts the account's tokens; connect again |
| 409 | `month_incomplete` | The month cannot be exported until `missingDays` are fetched |
| 429 | | Too many sign-in attempts |
| 500 | `unexpected` | Anything else; see the log |
| 502 | `service_unavailable` | The service is down or answers nonsense |
