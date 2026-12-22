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
The link between an **Account** and one outside service it draws data from, such as Fitatu or Suunto. Signing in to BodyStack is not a connection.
_Avoid_: Integration login, integration session

**Eaten**:
The calories and nutrients of everything entered in Fitatu for a **Day**. An entry counts as eaten as soon as it exists; there is no separate confirmation.
_Avoid_: Planned, consumed, intake

**Burned**:
The energy used during a **Day**: **Resting energy**, **Daily movement** and every **Workout** added together, with no calorie counted twice.
_Avoid_: Activity calories, total energy consumption

**Resting energy**:
What the body would use with no movement at all, counted for the time outside any **Workout**. The calories Suunto reports
for a workout already include it.
_Avoid_: BMR calories, basal burn

**Daily movement**:
Energy used by moving outside any **Workout**.
_Avoid_: Activity, NEAT

**Workout**:
A training session recorded in Suunto. Energy used while it lasts belongs to the workout, not to **Daily movement**.
_Avoid_: Activity, exercise, training

**Balance**:
**Eaten** minus **Burned** for a **Day**. A negative balance is a deficit, a positive one a surplus. An **Incomplete day** has no balance.
_Avoid_: Net calories, difference

**Day**:
One calendar date in the person's own time zone. A night's sleep belongs to the day the person wakes up.
_Avoid_: Date entry, day summary

**Incomplete day**:
A past **Day** with no meals or no watch data. It is left out of averages.
_Avoid_: Empty day, error day

**Current day**:
Today, shown up to the present moment. It is unfinished rather than incomplete.
_Avoid_: Live day
