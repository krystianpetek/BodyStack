import type { Burned, DayView, Eaten, Meal, MonthDay, MonthView, Workout } from '../../api/contract'
import { addDays } from '../shared/dates'

/** Made-up data for the preview page and the tests. None of it comes from a real person. */

const mealNames: Record<string, string> = {
  breakfast: 'Śniadanie',
  second_breakfast: 'II śniadanie',
  lunch: 'Lunch',
  dinner: 'Obiad',
  snack: 'Przekąska',
  supper: 'Kolacja',
}

export function meal(key: string, kcal: number, items: Meal['items'] = [], name = mealNames[key] ?? key): Meal {
  return { key, name, kcal, items }
}

export function workout(changes: Partial<Workout> = {}): Workout {
  return {
    id: 'run',
    type: 'running',
    startTime: '2026-12-21T17:10:00+01:00',
    durationSeconds: 4500,
    kcal: 980,
    distanceMeters: 14200,
    ascentMeters: 96,
    avgHeartRate: 151,
    ...changes,
  }
}

export function eaten(meals: Meal[]): Eaten {
  return {
    kcal: meals.reduce((sum, { kcal }) => sum + kcal, 0),
    protein: 148.2,
    fat: 84.4,
    carbohydrate: 322.1,
    fiber: 34.6,
    sugars: 71,
    salt: 5.2,
    meals,
  }
}

export function burned(resting: number, dailyMovement: number, workouts: Workout[] = []): Burned {
  const kcal = workouts.reduce((sum, workout) => sum + workout.kcal, resting + dailyMovement)
  return { kcal, resting, dailyMovement, workouts }
}

const usualMeals = [
  meal('breakfast', 520, [
    { name: 'Płatki owsiane', kcal: 290 },
    { name: 'Mleko 2%', kcal: 125 },
    { name: 'Banan', kcal: 105 },
  ]),
  meal('second_breakfast', 310, [
    { name: 'Bułka grahamka z twarogiem', kcal: 260 },
    { name: 'Pomidor', kcal: 50 },
  ]),
  meal('dinner', 780, [
    { name: 'Makaron pełnoziarnisty', kcal: 420 },
    { name: 'Sos pomidorowy z soczewicą', kcal: 270 },
    { name: 'Parmezan', kcal: 90 },
  ]),
  meal('snack', 240, [{ name: 'Orzechy włoskie', kcal: 240 }]),
  meal('supper', 790, [
    { name: 'Tortilla z kurczakiem', kcal: 610 },
    { name: 'Jogurt naturalny', kcal: 180 },
  ]),
]

/** A complete day unless the changes say otherwise. The balance follows from the two sides. */
export function day(changes: Partial<DayView> = {}): DayView {
  const date = changes.date ?? '2026-12-21'
  const result: DayView = {
    date,
    state: 'complete',
    missing: [],
    asOf: null,
    eaten: eaten(usualMeals),
    burned: burned(1720, 610, [workout()]),
    sleep: { seconds: 27600, nightSeconds: 27600, napSeconds: 0 },
    recentNights: [26100, 25440, null, 24900, 26760, 29700, 27600].map((seconds, index) => ({
      date: addDays(date, index - 6),
      seconds,
    })),
    balance: null,
    ...changes,
  }
  if (result.burned) {
    // The same workout is used on several days, so give it the right date.
    const workouts = result.burned.workouts.map(item => ({ ...item, startTime: date + item.startTime.slice(10) }))
    result.burned = { ...result.burned, workouts }
  }
  if (result.state === 'complete' && result.eaten && result.burned) {
    result.balance = result.eaten.kcal - result.burned.kcal
  }
  return result
}

const ride = workout({ id: 'ride', type: 'cycling', kcal: 640, distanceMeters: 31000, durationSeconds: 5400 })
const gym = workout({
  id: 'gym',
  type: 'gym',
  kcal: 210,
  distanceMeters: null,
  ascentMeters: null,
  durationSeconds: 2700,
})
const noNight = { sleep: null, recentNights: day().recentNights.map(night => ({ ...night, seconds: null })) }

export const days = {
  deficit: day(),
  surplus: day({ date: '2026-12-20', burned: burned(1720, 590) }),
  balanced: day({ date: '2026-12-18', burned: burned(1720, 510, [workout({ kcal: 410, distanceMeters: 6000 })]) }),
  current: day({
    date: '2026-12-22',
    state: 'current',
    asOf: '2026-12-22T10:00:00+01:00',
    eaten: eaten([usualMeals[0]]),
    burned: burned(717, 140),
  }),
  currentWithoutMeals: day({
    date: '2026-12-22',
    state: 'current',
    asOf: '2026-12-22T06:30:00+01:00',
    missing: ['meals'],
    eaten: null,
    burned: burned(466, 35),
  }),
  currentWithoutWatch: day({
    date: '2026-12-22',
    state: 'current',
    asOf: '2026-12-22T10:00:00+01:00',
    missing: ['watch'],
    eaten: eaten([usualMeals[0]]),
    burned: null,
    ...noNight,
  }),
  currentWithNothing: day({
    date: '2026-12-22',
    state: 'current',
    asOf: '2026-12-22T00:20:00+01:00',
    missing: ['meals', 'watch'],
    eaten: null,
    burned: null,
    ...noNight,
  }),
  withoutMeals: day({
    date: '2026-12-09',
    state: 'incomplete',
    missing: ['meals'],
    eaten: null,
    burned: burned(1720, 560),
  }),
  withoutWatch: day({ date: '2026-12-15', state: 'incomplete', missing: ['watch'], burned: null, ...noNight }),
  withNothing: day({
    date: '2026-12-16',
    state: 'incomplete',
    missing: ['meals', 'watch'],
    eaten: null,
    burned: null,
    ...noNight,
  }),
  future: day({
    date: '2026-12-29',
    state: 'future',
    missing: ['meals', 'watch'],
    eaten: null,
    burned: null,
    ...noNight,
  }),
  futureWithMeals: day({
    date: '2026-12-23',
    state: 'future',
    missing: ['watch'],
    eaten: eaten(usualMeals.slice(0, 3)),
    burned: null,
    ...noNight,
  }),
  withoutWorkout: day({ date: '2026-12-17', burned: burned(1720, 1030) }),
  severalWorkouts: day({ date: '2026-12-19', burned: burned(1720, 480, [workout({ kcal: 560 }), ride, gym]) }),
  workoutWithoutDistance: day({ date: '2026-12-16', burned: burned(1720, 720, [gym]) }),
  workoutWithoutKcal: day({
    date: '2026-12-13',
    burned: burned(1720, 720, [workout({ type: 'swimming', kcal: 0, distanceMeters: 800, ascentMeters: null })]),
  }),
  workoutPastMidnight: day({
    date: '2026-12-12',
    burned: burned(1720, 720, [
      workout({ type: 'hiking', kcal: 1100, startTime: '2026-12-12T21:30:00+01:00', durationSeconds: 16200 }),
    ]),
  }),
  withoutSleep: day({ date: '2026-12-11', ...noNight }),
  withNap: day({ date: '2026-12-10', sleep: { seconds: 28800, nightSeconds: 27000, napSeconds: 1800 } }),
  extreme: day({
    date: '2026-12-05',
    eaten: eaten([
      meal('breakfast', 640),
      meal('snack', 15, [{ name: 'Mięta', kcal: 15 }]),
      meal(
        'custom-1',
        1240,
        [{ name: 'Pierogi ruskie ze śmietaną, cebulą i skwarkami, porcja z dokładką po biegu', kcal: 1240 }],
        'Późny obiad u babci po bardzo długim biegu w górach z całą rodziną',
      ),
      meal('supper', 900),
    ]),
    burned: burned(1720, 380, [
      workout({ type: 'trail_running', kcal: 4000, distanceMeters: 52300, durationSeconds: 25200, ascentMeters: 2140 }),
    ]),
  }),
  bigSurplus: day({
    date: '2026-12-06',
    eaten: eaten([...usualMeals, meal('custom-2', 1190, [], 'Urodziny')]),
    burned: burned(1720, 610),
  }),
  tinyMeals: day({
    date: '2026-12-07',
    eaten: eaten([
      ...['Kawa z mlekiem', 'Mandarynka', 'Kostka czekolady', 'Garść migdałów'].map((name, index) =>
        meal(`custom-${index}`, [15, 38, 55, 120][index], [], name),
      ),
      meal('dinner', 1450),
    ]),
    burned: burned(1720, 95),
  }),
}

interface MonthPlan {
  /** Balances by day of the month. `null` marks an incomplete day. */
  balances: (number | null)[]
  /** Days of the month that were never fetched. */
  pending?: number[]
  currentDay?: number
  isEmpty?: boolean
}

export function month(id: string, { balances, pending = [], currentDay, isEmpty = false }: MonthPlan): MonthView {
  let runningBalance = 0
  const days = balances.map((planned, index): MonthDay => {
    const number = index + 1
    const isPending = pending.includes(number)
    const isPast = currentDay === undefined || number < currentDay
    const balance = isPast && !isPending ? planned : null
    runningBalance += balance ?? 0
    const state = !isPast
      ? number === currentDay
        ? 'current'
        : 'future'
      : balance === null
        ? 'incomplete'
        : 'complete'
    const isMissing = state === 'incomplete'
    const hasMeals = !isPending && (state === 'complete' || (isMissing && number % 2 === 0))
    const hasWatch = !isEmpty && (state === 'complete' || (isMissing && (isPending || number % 2 === 1)))

    return {
      date: `${id}-${String(number).padStart(2, '0')}`,
      state,
      missing: isMissing && !isPending ? [number % 2 === 0 ? 'watch' : 'meals'] : [],
      pending: isPending,
      eaten: state === 'current' ? 520 : hasMeals ? 2600 + (balance ?? 0) : null,
      burned: state === 'current' ? 857 : hasWatch ? 2600 : null,
      balance,
      runningBalance,
    }
  })

  const complete = days.filter(day => day.balance !== null)
  const average = (kcal: number) => Math.round(kcal / complete.length)
  return {
    month: id,
    days,
    averages:
      complete.length === 0
        ? null
        : {
            days: complete.length,
            eaten: average(2600 * complete.length + runningBalance),
            burned: 2600,
            balance: average(runningBalance),
          },
  }
}

const december = [
  90, 210, -130, 280, -270, 90, 240, -40, null, -310, 240, -410, 200, 240, null, -40, -40, 320, -640, 370, -670,
  ...Array<null>(10).fill(null),
]

export const months = {
  usual: month('2026-12', { balances: december, currentDay: 22 }),
  finished: month('2026-11', {
    balances: Array.from({ length: 30 }, (_, index) =>
      index === 12 ? null : index === 20 ? 0 : [-420, -610, 180, -350, -90, 260, -540][index % 7],
    ),
  }),
  pending: month('2026-10', {
    balances: Array.from({ length: 31 }, (_, index) => [-220, 160, -90, 310][index % 4]),
    pending: [8, 9, 10, 24, 25],
  }),
  firstDay: month('2026-12', { balances: december, currentDay: 1 }),
  extreme: month('2026-08', {
    balances: Array.from({ length: 31 }, (_, index) => (index === 14 ? -4100 : index % 9 === 0 ? 1500 : -780)),
  }),
  tiny: month('2026-09', { balances: Array.from({ length: 30 }, (_, index) => [3, -8, 12, 0][index % 4]) }),
  empty: month('2026-07', {
    isEmpty: true,
    balances: Array<null>(31).fill(null),
    pending: Array.from({ length: 31 }, (_, index) => index + 1),
  }),
}
