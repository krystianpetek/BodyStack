# intervals.icu stands in for Fitatu and Suunto

The app reads Fitatu and Suunto the way their own apps do, without a promise from either that this goes on working. It can stop for a day or for good. Many people already have the same data in intervals.icu: Fitatu sends its calories there, and watches send sleep and workouts. It has a documented API and gives all of it for the key that already brings the **Weight**. So a day can go on being useful when one of the two is gone.

Two sources for one thing are also the easiest way to count it twice. So intervals.icu is a **Stand-in** and never a second source: it is used only where the real one has nothing and *cannot answer*, which means that it is not connected, that its connection has expired, or that its last answer was a failure. `DayReader` decides this for the whole app.

## Eaten

- Meals from Fitatu always win, also stored ones of a connection that no longer works. The two are never added together.
- Fitatu that is slow, or was not asked yet, can still answer. The day waits as before, so no number appears only to be replaced.
- intervals.icu gives one total for a day. It is shown as one, with where it is from. A day without a total, or with 0, is missing and not a day without food.
- With whole watch data the day gets a **Balance** and counts in months, years, checks and race plans like any other. Like meals, a total that was fetched before the day ended is not the last word, and gives no balance until it is fetched again.
- When Fitatu has meals again, they take the place of the total by themselves.

## Watch

- intervals.icu knows no **Daily movement**. A day without the watch therefore has no **Burned** and no **Balance**, whatever else is known about it.
- The night and the workouts are chosen apart, because the watch may have sent one and not the other. There is never more than one source for a night.
- A workout that is stored from Suunto is shown once. The one in intervals.icu counts as the same when their times overlap.
- The API does not say whether the calories of a workout contain **Resting energy**, which is what [ADR 0004](0004-workout-calories-include-resting-energy.md) needs to know. They are shown as workout calories and are part of no sum.
- People report that sleep sent from Suunto to intervals.icu is too short, so its source is always named, and questions about nights leave it out: some nights measured in another way would look like a difference.

## Races

Races from the calendar there are offered on the race page. They never change a **Race** of the person's own. When one looks like a race the person has entered, the page asks. When the date there is another one, the page says so and offers to move the race. A race deleted there is only not offered any more.

## Consequences

- One request brings weight, calories, sleep, HRV and resting heart rate. Workouts and races take one more each. The app asks at most once an hour and waits when intervals.icu asks it to. Trouble with workouts or races leaves the rest and the connection alone.
- The app asks for named fields only, never for a route, and never writes anything there. Disconnecting deletes all of it. The person's own races stay.
- Activities that came to intervals.icu from Strava may not be passed on by it, and arrive empty. They are skipped.
- The totals can be behind Fitatu, because it is not known how often Fitatu sends them. The page says so.
