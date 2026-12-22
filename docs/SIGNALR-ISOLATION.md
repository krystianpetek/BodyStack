# Live updates reach one account only

Recalculating a month runs in the background and reports progress over SignalR at `/hubs/months`.

- The hub requires sign-in, and a connection closes when the sign-in expires.
- The worker sends every message to `Clients.User(accountId)`. The account comes from the job, and SignalR takes a connection's account from the sign-in cookie, so a client never says who it is.
- The hub has no methods for clients to call. They can only listen.

| Message | Content |
| --- | --- |
| `Progress` | `{ month, done, total, error }`, where `error` is a code from [Errors](../BodyStack.Server/docs/EXCEPTIONS.md) when the job stopped early |
| `DayReady` | `{ date }`, after a day's meals were fetched |

`SeparationTests` runs two accounts side by side and checks that neither hears about the other.
