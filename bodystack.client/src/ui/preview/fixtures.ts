import type { Burned, DataSource, DayView, Eaten, HistoryImport, Meal, MonthDay, MonthView, Sleep, Updates, Workout } from '../../api/contract'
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

/** Nothing newer is on its way unless the changes say so. */
export function updates(changes: Partial<Updates> = {}): Updates {
  return { checking: [], failed: [], expired: [], ...changes }
}

export function meal(key: string, kcal: number, items: Meal['items'] = [], name = mealNames[key] ?? key): Meal {
  return { key, name, kcal, items }
}

export function workout(changes: Partial<Workout> = {}): Workout {
  const kcal = changes.kcal ?? 980
  return {
    id: 'run',
    type: 'running',
    startTime: '2026-12-21T17:10:00+01:00',
    durationSeconds: 4500,
    kcal,
    wholeKcal: kcal || null,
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
    source: 'fitatu',
  }
}

/** One total for the day, without most of the nutrients. */
export function eatenElsewhere(kcal: number): Eaten {
  return { kcal, protein: 131.4, fat: 80, carbohydrate: 290.5, fiber: null, sugars: null, salt: null, meals: [], source: 'intervals' }
}

export function burned(resting: number, dailyMovement: number, workouts: Workout[] = []): Burned {
  const inWorkouts = workouts.reduce((sum, workout) => sum + workout.kcal, 0)
  const overlap = Math.round(inWorkouts * 0.6)
  const inSamples = dailyMovement + overlap
  return {
    kcal: resting + dailyMovement + inWorkouts,
    resting,
    dailyMovement,
    workouts,
    inSamples,
    inWorkouts,
    countedTwice: inSamples + inWorkouts,
    overlap,
    restingPerDay: 0,
    restingSeconds: 0,
    from: '',
    to: '',
    samples: [],
  }
}

/** Places the energy of a day in time: movement from seven in the morning, and the overlap during workouts. */
function inTime(burned: Burned, date: string, asOf: string | null): Burned {
  const from = `${date}T00:00:00+01:00`
  const to = asOf ?? `${addDays(date, 1)}T00:00:00+01:00`
  const passed = (Date.parse(to) - Date.parse(from)) / 1000
  // The same workout is used on several days, so give it the right date.
  const workouts = burned.workouts.map(item => ({ ...item, startTime: date + item.startTime.slice(10) }))
  const spans = workouts
    .filter(({ kcal }) => kcal > 0)
    .map(({ startTime, durationSeconds }) => {
      const start = (Date.parse(startTime) - Date.parse(from)) / 1000
      return [start, Math.min(passed, start + durationSeconds)]
    })

  const times = Array.from({ length: Math.ceil(passed / 600) }, (_, index) => {
    const at = index * 600
    const seconds = Math.min(600, passed - at)
    const covered = spans.reduce((sum, [start, end]) => sum + Math.max(0, Math.min(at + seconds, end) - Math.max(at, start)), 0)
    const during = Math.min(seconds, covered)
    const isAwake = at >= Math.min(7 * 3600, passed / 2) && at < 23 * 3600
    return { at, seconds, during, outside: isAwake ? (seconds - during) * (1 + ((index * 7) % 5)) : 0 }
  })
  const share = (part: number, whole: number, kcal: number) => (whole > 0 ? (part / whole) * kcal : 0)
  const total = (name: 'during' | 'outside') => times.reduce((sum, time) => sum + time[name], 0)

  const restingSeconds = passed - spans.reduce((sum, [start, end]) => sum + end - start, 0)
  return {
    ...burned,
    workouts,
    from,
    to,
    restingSeconds,
    restingPerDay: Math.round((burned.resting * 86400) / restingSeconds),
    samples: times.map(({ at, seconds, during, outside }) => {
      const duringWorkouts = share(during, total('during'), burned.overlap)
      return { at, seconds, duringWorkouts, kcal: duringWorkouts + share(outside, total('outside'), burned.dailyMovement) }
    }),
  }
}

export function sleep(nightMinutes: number, napMinutes = 0, changes: Partial<Sleep> = {}): Sleep {
  const [deep, rem, awake] = [0.24, 0.21, 0.05].map(part => Math.round(nightMinutes * part))
  const night: Sleep['parts'] = [
    { kind: 'deep', minutes: deep },
    { kind: 'light', minutes: nightMinutes - deep - rem - awake },
    { kind: 'rem', minutes: rem },
    { kind: 'awake', minutes: awake },
  ]
  return {
    seconds: (nightMinutes + napMinutes) * 60,
    nightSeconds: nightMinutes * 60,
    napSeconds: napMinutes * 60,
    minutes: nightMinutes + napMinutes,
    parts: napMinutes > 0 ? [...night, { kind: 'nap', minutes: napMinutes }] : night,
    awakeOutsideMinutes: null,
    sessions: [
      { start: '2026-12-20T22:50:00+01:00', end: '2026-12-21T06:30:00+01:00', isNap: false },
      ...(napMinutes > 0
        ? [{ start: '2026-12-21T14:00:00+01:00', end: '2026-12-21T14:30:00+01:00', isNap: true }]
        : []),
    ],
    avgHrv: 61,
    lowestHeartRate: 46,
    ...changes,
  }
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
    sleep: sleep(460),
    recentNights: [26100, 25440, null, 24900, 26760, 29700, 27600].map((seconds, index) => ({
      date: addDays(date, index - 6),
      seconds,
      isFromIntervals: false,
    })),
    balance: null,
    updates: updates(),
    standIn: null,
    ...changes,
  }
  if (result.burned) result.burned = inTime(result.burned, date, result.asOf)
  if (result.state === 'complete' && result.eaten && result.burned) {
    result.balance = result.eaten.kcal - result.burned.kcal
  }
  return result
}

const ride = workout({
  id: 'ride',
  type: 'cycling',
  startTime: '2026-12-21T08:20:00+01:00',
  kcal: 640,
  distanceMeters: 31000,
  durationSeconds: 5400,
})
const gym = workout({
  id: 'gym',
  type: 'gym',
  startTime: '2026-12-21T12:45:00+01:00',
  kcal: 210,
  distanceMeters: null,
  ascentMeters: null,
  durationSeconds: 2700,
})
const noNight = { sleep: null, recentNights: day().recentNights.map(night => ({ ...night, seconds: null })) }

/** A past day of which not everything has come yet. */
function open(absent: DataSource[], news: Partial<Updates>): DayView {
  return day({
    state: 'incomplete',
    updates: updates(news),
    ...(absent.includes('meals') ? { eaten: null } : {}),
    ...(absent.includes('watch') ? { burned: null, ...noNight } : {}),
  })
}

export const days = {
  waiting: open(['meals', 'watch'], { checking: ['meals', 'watch'] }),
  waitingForMeals: open(['meals'], { checking: ['meals'] }),
  waitingForWatch: open(['watch'], { checking: ['watch'] }),
  mealsFailed: open(['meals'], { failed: ['meals'] }),
  watchFailed: open(['watch'], { failed: ['watch'] }),
  bothFailed: open(['meals', 'watch'], { failed: ['meals', 'watch'] }),
  mealsUpToExpiry: open([], { expired: ['meals'] }),
  deficit: day(),
  surplus: day({ date: '2026-12-20', burned: burned(1720, 590) }),
  eatenElsewhere: day({ eaten: eatenElsewhere(2480) }),
  waitingForIntervals: open(['meals'], { checking: ['intervals'] }),
  eatenEarly: { ...day({ eaten: eatenElsewhere(1240) }), state: 'incomplete', balance: null } satisfies DayView,
  watchElsewhere: day({
    state: 'incomplete',
    missing: ['watch'],
    burned: null,
    sleep: null,
    recentNights: noNight.recentNights.map((night, index) =>
      index > 2 ? { ...night, seconds: 23400 + index * 420, isFromIntervals: true } : night,
    ),
    standIn: {
      workouts: [
        {
          id: 'i1',
          type: 'running',
          startTime: '2026-12-21T17:10:00+01:00',
          durationSeconds: 4500,
          kcal: 980,
          distanceMeters: 14200,
          ascentMeters: 96,
          avgHeartRate: 151,
          isFromIntervals: true,
        },
      ],
      night: { seconds: 25920, hrv: 58, restingHeartRate: 47 },
    },
  }),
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
      workout({ type: 'hiking', kcal: 1100, wholeKcal: 1980, startTime: '2026-12-12T21:30:00+01:00', durationSeconds: 16200 }),
    ]),
  }),
  withoutSleep: day({ date: '2026-12-11', ...noNight }),
  withNap: day({ date: '2026-12-10', sleep: sleep(450, 30) }),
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
      eatenSource: state === 'current' || hasMeals ? 'fitatu' : null,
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
    updates: updates(),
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
  eatenElsewhere: withEatenElsewhere(month('2026-11', { balances: Array.from({ length: 30 }, (_, index) => [-420, 180, -90][index % 3]) })),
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

function withEatenElsewhere(view: MonthView): MonthView {
  return { ...view, days: view.days.map((day, index) => (index > 24 ? { ...day, eatenSource: 'intervals' } : day)) }
}

export const historyImports = {
  none: historyImport({ status: 'none' }),
  running: historyImport({ status: 'running', month: '2026-03', daysDone: 12, daysTotal: 31, monthsDone: 9, monthsTotal: 38 }),
  looking: historyImport({ status: 'running', month: '2023-09', daysDone: 4, daysTotal: 30, monthsDone: 39 }),
  stopped: historyImport({ status: 'stopped', month: '2026-03', daysDone: 12, daysTotal: 31, monthsDone: 9, monthsTotal: 38 }),
  failed: historyImport({ status: 'failed', month: '2026-03', daysDone: 12, daysTotal: 31, error: 'service_unavailable' }),
  finished: historyImport({ status: 'finished', firstWatchDate: '2023-11-04', firstMealDate: '2025-02-17' }),
}

function historyImport(changes: Partial<HistoryImport>): HistoryImport {
  return {
    status: 'none',
    month: null,
    daysDone: 0,
    daysTotal: 0,
    monthsDone: 0,
    monthsTotal: null,
    firstWatchDate: null,
    firstMealDate: null,
    error: null,
    ...changes,
  }
}
