# BodyStack

Brings a person's meals from Fitatu and their activity, workouts and sleep from Suunto together in one place.

## Language

**Demo**:
A public view of BodyStack that anyone can open without signing in. It shows only made-up data, never a real person's.
_Avoid_: Trial, guest account, sandbox

**Visitor**:
Someone looking at the **Demo**. All visitors share one **Account**, but each follows only the recalculations they started.
_Avoid_: Guest, anonymous user, demo user

**Account**:
A person's identity in BodyStack. Everything BodyStack knows about someone belongs to exactly one account.
_Avoid_: Fitatu user, session, login

**Connection**:
The link between an **Account** and one outside service it draws data from, such as Fitatu, Suunto or intervals.icu. Signing in to BodyStack is not a connection.
_Avoid_: Integration login, integration session

**Eaten**:
The calories and nutrients of everything entered in Fitatu for a **Day**. An entry counts as eaten as soon as it exists; there is no separate confirmation. When Fitatu cannot answer, the total from intervals.icu is its **Stand-in**.
_Avoid_: Planned, consumed, intake

**Burned**:
The energy used during a **Day**: **Resting energy**, **Daily movement** and every **Workout** added together, with no calorie counted twice.
_Avoid_: Activity calories, total energy consumption

**Stand-in**:
Data from intervals.icu, shown where Fitatu or Suunto has nothing and cannot answer. It is never added to theirs, and gives way as soon as they have something.
_Avoid_: Backup, fallback, second source

**Resting energy**:
What the body would use with no movement at all, counted for the time outside any **Workout**. The calories Suunto reports
for a workout already include it.
_Avoid_: BMR calories, basal burn

**Daily movement**:
Energy used by moving outside any **Workout**.
_Avoid_: Activity, NEAT

**Workout**:
A training session recorded in Suunto, or in intervals.icu as a **Stand-in**. Energy used while it lasts belongs to the workout, not to **Daily movement**.
_Avoid_: Activity, exercise, training

**Overlap**:
The part of the watch's activity samples that covers the time of a **Workout**. It is taken away, so nothing counts twice.
_Avoid_: Duplicate, correction

**Night**:
Sleep that the watch does not call a nap, split into stages when the watch gives them. It belongs to the **Day** the person wakes up.
_Avoid_: Sleep session, sleep record

**Nap**:
A short sleep outside the **Night**. It adds to the sleep of the **Day** on which it ends.
_Avoid_: Daytime sleep

**Weight**:
What a person weighed on a **Day**, entered by hand, read from a file or fetched from intervals.icu. A **Day** shows one: the person's own wins over a fetched one.
_Avoid_: Body mass, measurement

**Check**:
A question to the person's own data, and its answer. Either whether nights after days of one kind differ from the others, or whether the watch agrees with food and **Weight**. It finds relations, never causes.
_Avoid_: Insight, correlation, experiment

**Hard workout**:
A **Workout** with a load that only the hardest quarter of the person's own workouts of the last 12 months reaches.
_Avoid_: Intense workout, key session

**Balance**:
**Eaten** minus **Burned** for a **Day**. A negative balance is a deficit, a positive one a surplus. An **Incomplete day** has no balance.
_Avoid_: Net calories, difference

**Day**:
One calendar date in the person's own time zone. A night's sleep belongs to the day the person wakes up.
_Avoid_: Date entry, day summary

**Incomplete day**:
A past **Day** with no meals or no watch data. It is left out of averages.
_Avoid_: Empty day, error day

**History import**:
Fetching everything the services have, from the newest day back to the first one. Recalculating a month is something else: it covers one month and is ready within a minute.
_Avoid_: Sync, backfill

**Explanation**:
The steps that lead to a number of a **Day**. They come from the same calculation as the number, never from a second one.
_Avoid_: Lineage, breakdown, audit

**Current day**:
Today, shown up to the present moment. It is unfinished rather than incomplete.
_Avoid_: Live day

**Race**:
A run somebody plans, with a name, a date and a **Route**. It is not a **Workout**, which has already happened.
_Avoid_: Event, competition

**Planned race**:
A race in the calendar of intervals.icu. It is only offered: it becomes a **Race** when the person starts a plan from it, or says that it is one of theirs.
_Avoid_: Synced race, calendar event

**Route**:
The distance of a **Race** and, when a GPX file was given, its heights at even distances. It never has positions.
_Avoid_: Track, map, trace

**Race plan**:
What the person means to do: the time at the finish, the carbohydrate eaten the day before, and the gels on the way.
_Avoid_: Strategy, schedule

**Carbohydrate store**:
The carbohydrate in the liver and the leg muscles. It **runs low** when less than a tenth of the store at the start is left.
_Avoid_: Tank, energy, glycogen (only a part of the calculation)

**Long run**:
A run of more than 15 km.
_Avoid_: Long workout
