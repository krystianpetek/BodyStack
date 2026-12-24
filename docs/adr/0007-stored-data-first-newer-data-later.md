# Stored data first, newer data later

A day used to wait for Fitatu and then for Suunto each time it was opened, although its meals were stored. Suunto sends its whole history at once, so with a slow answer every page took as long as the services did, and leaving the page threw the answer away.

Now a page is built from what is known, and `BackgroundFetches` gets anything newer without keeping the page waiting. When a fetch ends, `Fetched` on the hub tells the person's open pages, and they ask again.

## Consequences

- Each side of a day comes on its own. A side that is on its way or could not be fetched is not **missing**, and a day without both sides has no balance.
- One fetch runs for an account, a source and a day, however many pages need it. It has a time limit, and it goes on when the person leaves the page.
- A day is asked for again when it is opened more than 30 seconds after the last time. A day that ended more than a week ago and was fetched after its end is asked for at most once a day.
- The history import lets a day that somebody has opened go first.
- The samples of the watch are kept in memory, up to a limit for all accounts together. After a restart they are read from the database ([ADR 0009](0009-the-watch-samples-are-stored-packed-by-month.md)). Only an account whose watch data never came yet waits for the export: days show meals and sleep until then, while months, years and checks wait.
- A Fitatu connection expires only when Fitatu refuses to renew it. The token is renewed a few minutes before it ends, and a 403 counts as a service that does not answer, because it can come from a guard against too many requests.
- Files wait for fresh watch data, because they cannot bring themselves up to date.
- The demo is not part of this: its data is there at once.
