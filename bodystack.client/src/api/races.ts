import { getJson, request } from './client'
import type { Updates } from './contract'

export interface Race {
  id: string
  name: string
  date: string
  distanceMeters: number
  ascentMeters: number
  /** Metres above the sea at even distances from the start to the finish. Null without a profile. */
  heights: number[] | null
}

/** What a GPX file says about a route. It never has positions. */
export interface Route {
  distanceMeters: number
  ascentMeters: number
  descentMeters: number
  heights: number[]
}

/** A race in the calendar of intervals.icu. It is only offered, and never changes a race of the person's own. */
export interface PlannedRace {
  id: string
  /** Empty when it has none there. */
  name: string
  date: string
  distanceMeters: number | null
  targetSeconds: number | null
  /** The person's own race that is this one. */
  raceId: string | null
  /** The person's own race that may be this one. Only the person can say. */
  suggestedRaceId: string | null
}

export interface PlannedRacesView {
  races: PlannedRace[]
  updates: Updates
}

export type NewRace = { name: string; date: string; distanceMeters: number; plannedId?: string } & (
  | { heights: number[] }
  | { ascentMeters: number }
)

export interface RacePlan {
  /** Time at the finish. */
  seconds: number
  /** In grams, on the day before the race. */
  carbohydrateDayBefore: number
  gels: number
  /** Carbohydrate in one gel. */
  gelGrams: number
}

export function isSamePlan(one: RacePlan, other: RacePlan): boolean {
  return (Object.keys(one) as (keyof RacePlan)[]).every(name => one[name] === other[name])
}

/** How much comes from the person's own runs: nothing, only the level, or distance and ascent apart. */
export type FitKind = 'published' | 'scaled' | 'fitted'

export interface Runner {
  kilograms: number
  /** Null when the weight comes from the profile in the watch. */
  kilogramsOn: string | null
  energyFit: FitKind
  energyRuns: number
  kcalPerKilometer: number | null
  kcalPer100MetersOfAscent: number | null
  paceFit: FitKind
  paceRuns: number
  secondsPerKilometer: number | null
  secondsPer100MetersOfAscent: number | null
  /** Aerobic capacity in ml/kg/min. */
  maxOxygen: number
  /** 0 when the capacity is only a typical one. */
  fitnessRuns: number
  usualCarbohydrate: number | null
}

export interface Range {
  low: number
  value: number
  high: number
}

/** Distances are in kilometres and carbohydrate is in grams. */
export interface Estimate {
  kcal: number
  carbohydrateUsed: number
  /** Percent of the most oxygen the person can use. */
  intensity: number
  start: Range
  finish: Range
  /** Null when the store most likely lasts. An end of the range is null when it is past the finish. */
  runsLow: { early: number | null; kilometer: number; late: number | null } | null
  /** Where the store gets low if things go worse than expected. */
  couldRunLowAt: number | null
  gelsAt: number[]
  /** At even distances from the start to the finish. */
  store: { low: number[]; value: number[]; high: number[] }
}

export interface RacePlanView {
  raceId: string
  plan: RacePlan
  isSaved: boolean
  /** The time to finish in that intervals.icu says for this race. */
  targetSeconds: number | null
  limits: { minSeconds: number; maxSeconds: number; maxCarbohydrate: number; maxGels: number }
  /** Null with too few runs. */
  suggested: { fast: number; likely: number; slow: number } | null
  /** Null when the body mass is not known, and then there is no estimate either. */
  runner: Runner | null
  estimate: Estimate | null
  updates: Updates
}

export const maxGpxBytes = 10 * 1024 * 1024

/** The demo names its race in the given language. */
export function getRaces(language: string, signal?: AbortSignal) {
  return getJson<Race[]>('/api/races', { signal, headers: { 'Accept-Language': language } })
}

export function getPlannedRaces(signal?: AbortSignal) {
  return getJson<PlannedRacesView>('/api/races/planned', { signal })
}

/** Leave the race out to say that it is another one. */
export async function setPlannedRace(id: string, raceId: string | null) {
  await request(`/api/races/planned/${encodeURIComponent(id)}/race`, { method: 'PUT', body: { raceId } })
}

/** Moves the person's own race to the day it has in intervals.icu. */
export async function movePlannedDate(id: string) {
  await request(`/api/races/planned/${encodeURIComponent(id)}/use-date`, { method: 'POST' })
}

/** Works out a plan and saves nothing. Whatever is left out comes from the saved plan or is suggested. */
export function getRacePlan(raceId: string, tried: Partial<RacePlan>, signal?: AbortSignal) {
  const query = new URLSearchParams({ race: raceId })
  if (tried.seconds !== undefined) query.set('seconds', String(tried.seconds))
  if (tried.carbohydrateDayBefore !== undefined) query.set('carbohydrate', String(tried.carbohydrateDayBefore))
  if (tried.gels !== undefined) query.set('gels', String(tried.gels))
  if (tried.gelGrams !== undefined) query.set('gelGrams', String(tried.gelGrams))
  return getJson<RacePlanView>(`/api/races/plan?${query}`, { signal })
}

/** The server answers with distance and heights, and keeps nothing of the file. */
export function readGpx(file: Blob) {
  return getJson<Route>('/api/races/route', {
    method: 'POST',
    body: file,
    headers: { 'Content-Type': 'application/gpx+xml' },
  })
}

export function addRace(race: NewRace) {
  return getJson<{ id: string }>('/api/races', { method: 'POST', body: race })
}

export async function saveRacePlan(raceId: string, plan: RacePlan) {
  await request(`/api/races/${raceId}/plan`, { method: 'PUT', body: plan })
}

export async function deleteRace(raceId: string) {
  await request(`/api/races/${raceId}`, { method: 'DELETE' })
}
