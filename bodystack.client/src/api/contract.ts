/** The shapes served by the BodyStack API. All energy is in whole kcal. */

export type DayState = 'complete' | 'incomplete' | 'current' | 'future'
export type MissingSide = 'meals' | 'watch'

export interface Meal {
  key: string
  name: string
  kcal: number
  items: { name: string; kcal: number }[]
}

export interface Eaten {
  kcal: number
  /** Nutrients are in grams with one decimal. */
  protein: number
  fat: number
  carbohydrate: number
  fiber: number
  sugars: number
  salt: number
  meals: Meal[]
}

export interface Workout {
  id: string
  /** Stable lowercase key such as 'running'. */
  type: string
  startTime: string
  durationSeconds: number
  /** Only the part that belongs to this day. 0 when the watch recorded no calories. */
  kcal: number
  distanceMeters: number | null
  ascentMeters: number | null
  avgHeartRate: number | null
}

export interface Burned {
  kcal: number
  resting: number
  dailyMovement: number
  workouts: Workout[]
}

export interface DayView {
  date: string
  state: DayState
  missing: MissingSide[]
  /** ISO time with offset, set only for the current day. */
  asOf: string | null
  eaten: Eaten | null
  burned: Burned | null
  sleep: { seconds: number; nightSeconds: number; napSeconds: number } | null
  /** Seven nights ending with this day, oldest first. */
  recentNights: { date: string; seconds: number | null }[]
  /** Set only for complete days. */
  balance: number | null
}

export interface MonthDay {
  date: string
  state: DayState
  missing: MissingSide[]
  /** The day's meals were never fetched, so nothing can be said about them yet. */
  pending: boolean
  eaten: number | null
  burned: number | null
  balance: number | null
  /** Sum of the balances of complete days so far in the month. */
  runningBalance: number
}

export interface MonthView {
  month: string
  days: MonthDay[]
  averages: { days: number; eaten: number; burned: number; balance: number } | null
}

export interface Account {
  email: string
  isDemo: boolean
  /** The current date in the account's own time zone. */
  today: string
}

export type Service = 'fitatu' | 'suunto'
export type ConnectionStatus = 'connected' | 'expired' | 'disconnected'

export interface Connection {
  service: Service
  status: ConnectionStatus
}

export interface RecalculationProgress {
  month: string
  done: number
  total: number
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
