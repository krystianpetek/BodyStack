# Nights and workouts are kept, without routes

Days and months ask Suunto for watch data whenever they are opened. Comparing hundreds of nights, or drawing a year, cannot work that way. So every night, nap and workout that passes through the app is also stored in the database, and the **History import** fetches the older ones.

A route shows where somebody lives, so positions are never stored. From a workout we keep its totals, such as distance, ascent and heart rate.

## Consequences

- A value the watch did not give is stored as missing, never as 0. A zero would quietly pull an average down.
- **Eaten** and **Burned** are still worked out from fresh watch data, so a day never depends on what happened to be stored before.
- Disconnecting Suunto deletes the stored nights and workouts. Weights stay, because the person entered them.
