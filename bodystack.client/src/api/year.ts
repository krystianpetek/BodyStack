import { getJson } from './client'
import type { DayState, MissingSide } from './contract'

export interface YearDay {
  date: string
  state: Exclude<DayState, 'future'>
  missing: MissingSide[]
  /** The day's meals were never fetched, so nothing can be said about them yet. */
  pending: boolean
  eaten: number | null
  burned: number | null
  balance: number | null
  /** Metres of the longest run of the day. */
  run: number | null
}

export interface YearSummary {
  complete: number
  deficit: number
  surplus: number
  longRuns: number
  gaps: number
  averageEaten: number | null
  averageBurned: number | null
}

export interface YearView {
  /** Null for the last twelve months. */
  year: number | null
  /** Calendar years with any data, oldest first. */
  years: number[]
  from: string
  to: string
  /** From the first day with data until today or the end of the year. */
  days: YearDay[]
  summary: YearSummary
}

/** Leave the year out for the last twelve months. */
export function getYear(year: number | null, signal?: AbortSignal) {
  return getJson<YearView>(year === null ? '/api/year' : `/api/year?year=${year}`, { signal })
}
