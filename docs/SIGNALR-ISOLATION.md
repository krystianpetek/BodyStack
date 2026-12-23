# Live updates reach only whoever started the work

Recalculating a month, importing the whole history and fetching newer data for an open page run in the background and report over SignalR at `/hubs/months`.

- The hub requires sign-in, and a connection closes when the sign-in expires. Signing out elsewhere stops new connections within minutes, but one that is already open stays until its page is closed.
- The worker sends every message to `Clients.User(listenerId)`. The listener comes from the job, and `ListenerIdProvider` takes a connection's listener from the sign-in cookie, so a client never says who it is.
- The listener is the account. In the demo it is the visitor, because all visitors share one account: opening the demo puts a random visitor id into the cookie.
- Only the app's own pages can connect: a request with another `Origin` gets a 403. One address can hold 50 connections.
- The hub has no methods for clients to call. They can only listen.

| Message | Content |
| --- | --- |
| `Progress` | `{ month, done, total, error }`, where `error` is a code from [Errors](../BodyStack.Server/docs/EXCEPTIONS.md) when the job stopped early |
| `DayReady` | `{ date }`, after a day's meals were fetched |
| `HistoryProgress` | The same as `GET /api/history-import` answers, after every day of the import and when it stops |
| `Fetched` | `{ source, date }`, when a fetch has ended, well or not. It carries no data: the page asks for it itself. Never sent in the demo |

`SeparationTests` runs two accounts side by side and checks that neither hears about the other. `DemoTests` does the same with visitors of the demo.
