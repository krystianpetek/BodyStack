# The watch samples are stored, packed by month

[ADR 0007](0007-stored-data-first-newer-data-later.md) kept the samples of the watch in memory only. After every restart, and so after every update, days had no **Burned** until Suunto had sent the whole history again, and months, years and checks waited for it. With a slow Suunto that takes minutes, and with a broken one it never ends.

Now the samples are in the database, and Suunto only brings what is newer.

A sample is a time, an energy and a number of steps, every ten minutes. As rows they would be the largest table by far, with an index larger than the data, and nothing ever asks for a single one: a day needs its samples, and everything else needs all of them. So a month of samples is one compressed value (`PackedSamples`), and the whole history is read at once into `WatchMemory`.

Measured with made-up data that is more random than a real day, in a container with 1 GB of memory and 2 processors:

| | 3 years | 5 years |
| --- | --- | --- |
| Samples | 157,948 | 263,068 |
| Stored | 0.45 MB | 0.75 MB |
| First day after a restart, from the database | 0.22 s | 0.23 s |
| Reading and storing a whole export | 1.6 s | 2.6 s |
| Most memory the app took meanwhile | 279 MB | 301 MB |

## Consequences

- What is shown right after an export is what was stored, rounded in the same way, so the numbers do not change with a restart.
- Suunto still sends everything at once. Only the months that differ are written.
- Heart rate in the samples is not kept, because nothing uses it. Positions are never read ([ADR 0005](0005-nights-and-workouts-are-kept-without-routes.md)).
- When the connection expires, the days until then stay as they are. Later ones miss the watch.
- Disconnecting Suunto deletes the samples together with the nights and workouts, and deleting the account deletes everything. Data that came through an earlier connection is not shown after connecting again, because it could be another person's.
- The first byte of a month says how it is packed. A month that cannot be read counts as not stored, and comes again with the next export.
- The demo stores no samples: its watch makes them up faster than they could be read.
- An update from a version without stored samples needs one more export before the first day is whole.
