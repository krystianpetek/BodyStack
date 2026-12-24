/** The shapes served by the BodyStack API. All energy is in whole kcal. */

export type DayState = 'complete' | 'incomplete' | 'current' | 'future'
export type MissingSide = 'meals' | 'watch'

/** What the data is made of. */
export type DataSource = 'meals' | 'watch' | 'intervals'

/** What is shown is always the newest stored data. This says how getting anything newer is going. */
export interface Updates {
  /** Being fetched right now. */
  checking: DataSource[]
  /** Could not be fetched a moment ago. */
  failed: DataSource[]
  /** Shown as last fetched, because the connection has expired. */
  expired: DataSource[]
}

export interface Meal {
  key: string
  name: string
  kcal: number
  items: { name: string; kcal: number }[]
}

/** Meals from Fitatu always win. The total of intervals.icu stands in for them only when Fitatu cannot answer. */
export type EatenSource = 'fitatu' | 'intervals'

export interface Eaten {
  kcal: number
  /** Nutrients are in grams with one decimal. Null when the source does not say. */
  protein: number | null
  fat: number | null
  carbohydrate: number | null
  fiber: number | null
  sugars: number | null
  salt: number | null
  /** Empty when `source` is 'intervals', which only knows the whole day. */
  meals: Meal[]
  source: EatenSource
}

export interface Workout {
  id: string
  /** Stable lowercase key such as 'running'. */
  type: string
  startTime: string
  durationSeconds: number
  /** Only the part that belongs to this day. 0 when the watch recorded no calories. */
  kcal: number
  /** The number on the watch. More than `kcal` when the workout ran past midnight or overlapped with another one. */
  wholeKcal: number | null
  distanceMeters: number | null
  ascentMeters: number | null
  avgHeartRate: number | null
}

export interface Burned {
  kcal: number
  resting: number
  dailyMovement: number
  workouts: Workout[]
  /** All movement in the samples, also during workouts. */
  inSamples: number
  inWorkouts: number
  /** Samples and workouts simply added together. */
  countedTwice: number
  /** The part of the samples that workouts already cover. */
  overlap: number
  /** Resting energy for 24 hours, and the time outside workouts for which it counts. */
  restingPerDay: number
  restingSeconds: number
  /** The time the numbers cover, which for the current day ends now. */
  from: string
  to: string
  samples: BurnedSample[]
}

export interface BurnedSample {
  /** Seconds since `from`. */
  at: number
  seconds: number
  kcal: number
  /** The part of `kcal` that a workout already covers. */
  duringWorkouts: number
}

export type SleepPartKind = 'deep' | 'light' | 'rem' | 'awake' | 'unknown' | 'nap'

export interface Sleep {
  seconds: number
  nightSeconds: number
  napSeconds: number
  /** `seconds` in whole minutes, which the parts add up to exactly. */
  minutes: number
  parts: { kind: SleepPartKind; minutes: number }[]
  /** Time awake that Suunto did not count into the night. */
  awakeOutsideMinutes: number | null
  sessions: { start: string; end: string; isNap: boolean }[]
  avgHrv: number | null
  lowestHeartRate: number | null
}

export interface NightLength {
  date: string
  seconds: number | null
  isFromIntervals: boolean
}

/** What is known about a day without whole data from the watch. None of it is part of any sum. */
export interface StandIn {
  workouts: StandInWorkout[]
  night: { seconds: number | null; hrv: number | null; restingHeartRate: number | null } | null
}

export interface StandInWorkout extends Pick<
  Workout,
  'id' | 'type' | 'startTime' | 'durationSeconds' | 'distanceMeters' | 'ascentMeters' | 'avgHeartRate'
> {
  kcal: number | null
  isFromIntervals: boolean
}

export interface DayView {
  date: string
  state: DayState
  missing: MissingSide[]
  /** ISO time with offset, set only for the current day. */
  asOf: string | null
  eaten: Eaten | null
  burned: Burned | null
  sleep: Sleep | null
  /** Seven nights ending with this day, oldest first. */
  recentNights: NightLength[]
  /** Set only for complete days. */
  balance: number | null
  /** A side that is null, not named in `missing` and named here is on its way or could not be fetched. */
  updates: Updates
  standIn: StandIn | null
}

export interface MonthDay {
  date: string
  state: DayState
  missing: MissingSide[]
  /** Not everything about the day was fetched yet, so nothing can be said about what is missing. */
  pending: boolean
  eaten: number | null
  burned: number | null
  balance: number | null
  /** Sum of the balances of complete days so far in the month. */
  runningBalance: number
  eatenSource: EatenSource | null
}

export interface MonthView {
  month: string
  days: MonthDay[]
  averages: { days: number; eaten: number; burned: number; balance: number } | null
  updates: Updates
}

export interface Account {
  email: string
  isDemo: boolean
  /** The current date in the account's own time zone. */
  today: string
}

export type Service = 'fitatu' | 'suunto' | 'intervals'
export type ConnectionStatus = 'connected' | 'expired' | 'disconnected'

export interface Connection {
  service: Service
  status: ConnectionStatus
  /** What has come from there so far. Null for services that always give the same. */
  arrived?: Arrived[] | null
  /** More may still come in a moment. */
  isChecking?: boolean
}

export type Arrived = 'weight' | 'eaten' | 'sleep' | 'hrv' | 'restingHeartRate' | 'workouts' | 'races'

export const checkCauses = ['deficit', 'lateWorkout', 'hardWorkout', 'longRun', 'nap'] as const
export const checkEffects = ['hrv', 'lowestHeartRate', 'deepSleep', 'sleepLength'] as const
export type CheckCause = (typeof checkCauses)[number]
export type CheckEffect = (typeof checkEffects)[number]

export interface NightQuestion {
  cause: CheckCause
  effect: CheckEffect
}

export type LeftOutReason =
  | 'noNight'
  | 'notMeasured'
  | 'noMeals'
  | 'mealsPending'
  | 'noWatch'
  | 'workoutNotMeasured'

export interface NightGroup {
  nights: number
  average: number | null
}

/** Nights after days of one kind, compared with all others. Values are in ms, beats a minute or minutes. */
export interface NightCheck extends NightQuestion {
  from: string
  to: string
  answer: 'difference' | 'noDifference' | 'tooFewNights'
  /** In each group. */
  neededNights: number
  /** How many questions there are to try. */
  questions: number
  after: NightGroup
  others: NightGroup
  /** The nights after minus the others. Null when there are too few nights. */
  difference: number | null
  /** How far `difference` can be off. */
  margin: number | null
  hardWorkout: { measure: 'trainingStressScore' | 'kilocalories'; atLeast: number; workouts: number } | null
  leftOut: { reason: LeftOutReason; nights: number }[]
  nights: { date: string; value: number; after: boolean }[]
  updates: Updates
}

/** In weeks. */
export const watchPeriods = [3, 8, 12, 16]

/** The burned energy from the watch against what food and weight imply. Shares are fractions: 0.06 is 6%. */
export interface WatchCheck {
  weeks: number
  periods: number[]
  /** No shorter period gets a result. */
  reliableWeeks: number
  from: string
  to: string
  answer: 'difference' | 'noDifference' | 'tooUncertain' | 'tooFewWeights' | 'tooFewDays'
  days: number
  completeDays: number
  neededDays: number
  neededWeights: number
  watchKcal: number | null
  bodyKcal: number | null
  bodyMargin: number | null
  excess: number | null
  excessMargin: number | null
  /** The straight line through the weights, on the first and the last morning. */
  trendStart: number | null
  trendEnd: number | null
  weights: { date: string; kg: number }[]
  line: WatchLinePoint[]
  intervals: { status: ConnectionStatus; fetchedAt: string | null }
  updates: Updates
}

export interface WatchLinePoint {
  date: string
  byWatch: number
  byCorrectedWatch: number | null
  /** False when the day before had no balance, so an average day stands in for it. */
  isKnown: boolean
}

export interface Weight {
  date: string
  kg: number
  source: 'manual' | 'file' | 'intervals'
}

/** What a CSV file holds, before any of it is stored. */
export interface WeightPreview {
  count: number
  from: string
  to: string
  lowestKg: number
  highestKg: number
  newest: { date: string; kg: number }[]
  /** Days that already have a weight of the person's own. */
  replaced: number
  skipped: number
  skippedLines: number[]
}

/** A fetch has ended, well or not. */
export interface FetchEnded {
  source: DataSource
  /** Null when it concerns every day. */
  date: string | null
}

export interface RecalculationProgress {
  month: string
  done: number
  total: number
  error: string | null
}

export type HistoryImportStatus = 'none' | 'running' | 'stopped' | 'failed' | 'finished'

/** How far fetching the whole history is. It goes back in time, one day after another. */
export interface HistoryImport {
  status: HistoryImportStatus
  /** The month being fetched. */
  month: string | null
  daysDone: number
  daysTotal: number
  monthsDone: number
  /** Null when nobody knows how many are left. */
  monthsTotal: number | null
  firstWatchDate: string | null
  firstMealDate: string | null
  error: string | null
}

/** An API error. `code` is stable; codes this UI does not know get a general text. */
export interface Problem {
  code: string
  /** Dates that still need calculating, sent with 'month_incomplete'. */
  missingDays?: string[]
  /** How long to wait before trying again, when a limit was reached. */
  retryAfterSeconds?: number
}
