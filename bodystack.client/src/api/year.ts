import { getJson } from './client'
import type { DayState, MissingSide, Updates } from './contract'

export interface YearDay {
  date: string
  state: Exclude<DayState, 'future'>
  missing: MissingSide[]
  /** Not everything about the day was fetched yet, so nothing can be said about what is missing. */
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
  /** Days whose eaten calories come from intervals.icu. */
  eatenFromIntervals: number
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
  updates: Updates
}

/** Leave the year out for the last twelve months. */
export function getYear(year: number | null, signal?: AbortSignal) {
  return getJson<YearView>(year === null ? '/api/year' : `/api/year?year=${year}`, { signal })
}
