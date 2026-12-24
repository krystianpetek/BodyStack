import type { Estimate, PlannedRace, Race, RacePlanView, Runner } from '../../api/races'
import type { YearDay, YearView } from '../../api/year'
import { addDays } from '../shared/dates'
import { updates } from './fixtures'

/** Made-up data, like in `fixtures.ts`. */

const points = 101

function hills(kilometer: number): number {
  const hill = (top: number, width: number, height: number) => height * Math.exp(-(((kilometer - top) / width) ** 2))
  return Math.round(620 + 3 * kilometer + hill(6.4, 2.5, 430) + hill(14.6, 1.9, 330))
}

export const races = {
  mountains: {
    id: 'mountains',
    name: 'Półmaraton górski',
    date: '2027-01-23',
    distanceMeters: 21_100,
    ascentMeters: 890,
    heights: Array.from({ length: points }, (_, index) => hills((21.1 * index) / (points - 1))),
  },
  withoutFile: {
    id: 'without-file',
    name: 'Bieg przełajowy z bardzo długą nazwą, której organizator nie chciał skrócić',
    date: '2026-12-23',
    distanceMeters: 8_500,
    ascentMeters: 60,
    heights: null,
  },
} satisfies Record<string, Race>

export const plannedRaces: PlannedRace[] = [
  {
    id: 'moved',
    name: 'Półmaraton górski',
    date: '2027-01-30',
    distanceMeters: 21_100,
    targetSeconds: 9_900,
    raceId: 'mountains',
    suggestedRaceId: null,
  },
  {
    id: 'maybe',
    name: 'Bieg przełajowy',
    date: '2026-12-24',
    distanceMeters: 8_500,
    targetSeconds: null,
    raceId: null,
    suggestedRaceId: 'without-file',
  },
  {
    id: 'new',
    name: 'Maraton wiosenny',
    date: '2027-04-18',
    distanceMeters: 42_195,
    targetSeconds: 13_500,
    raceId: null,
    suggestedRaceId: null,
  },
  { id: 'bare', name: '', date: '2027-05-09', distanceMeters: null, targetSeconds: null, raceId: null, suggestedRaceId: null },
]

const fittedRunner: Runner = {
  kilograms: 74.2,
  kilogramsOn: '2026-12-21',
  energyFit: 'fitted',
  energyRuns: 161,
  kcalPerKilometer: 75.8,
  kcalPer100MetersOfAscent: 60.2,
  paceFit: 'fitted',
  paceRuns: 161,
  secondsPerKilometer: 338,
  secondsPer100MetersOfAscent: 341,
  maxOxygen: 49,
  fitnessRuns: 158,
  usualCarbohydrate: 332,
}

const publishedRunner: Runner = {
  ...fittedRunner,
  kilogramsOn: null,
  energyFit: 'published',
  energyRuns: 2,
  kcalPerKilometer: null,
  kcalPer100MetersOfAscent: null,
  paceFit: 'published',
  paceRuns: 2,
  secondsPerKilometer: null,
  secondsPer100MetersOfAscent: null,
  maxOxygen: 41,
  fitnessRuns: 0,
  usualCarbohydrate: null,
}

function falling(from: number, to: number, end = points - 1): number[] {
  return Array.from({ length: points }, (_, index) => Math.max(0, Math.round(from + ((to - from) * index) / end)))
}

export function estimate(changes: Partial<Estimate> = {}): Estimate {
  return {
    kcal: 2148,
    carbohydrateUsed: 321,
    intensity: 67,
    start: { low: 278, value: 340, high: 402 },
    finish: { low: 0, value: 21, high: 102 },
    runsLow: { early: 13.4, kilometer: 19.4, late: null },
    couldRunLowAt: null,
    gelsAt: [],
    store: { low: falling(278, 0), value: falling(340, 21), high: falling(402, 102) },
    ...changes,
  }
}

export const lasting = estimate({
  finish: { low: 38, value: 141, high: 243 },
  start: { low: 340, value: 412, high: 484 },
  runsLow: null,
  couldRunLowAt: 20.7,
  gelsAt: [4.2, 8.4, 12.7, 16.9],
  store: { low: falling(340, 38), value: falling(412, 141), high: falling(484, 243) },
})

export function racePlan(changes: Partial<RacePlanView> = {}): RacePlanView {
  return {
    raceId: 'mountains',
    updates: updates(),
    plan: { seconds: 10_500, carbohydrateDayBefore: 325, gels: 0, gelGrams: 25 },
    isSaved: false,
    targetSeconds: null,
    limits: { minSeconds: 7_200, maxSeconds: 15_600, maxCarbohydrate: 750, maxGels: 13 },
    suggested: { fast: 10_080, likely: 10_366, slow: 10_640 },
    runner: fittedRunner,
    estimate: estimate(),
    ...changes,
  }
}

export const racePlans = {
  runsLow: racePlan(),
  lasts: racePlan({
    plan: { seconds: 10_500, carbohydrateDayBefore: 500, gels: 4, gelGrams: 25 },
    isSaved: true,
    estimate: lasting,
  }),
  short: racePlan({ raceId: 'without-file', estimate: { ...lasting, couldRunLowAt: 8.1, gelsAt: [4.3] } }),
  scaled: racePlan({
    runner: {
      ...fittedRunner,
      energyFit: 'scaled',
      energyRuns: 6,
      kcalPerKilometer: null,
      kcalPer100MetersOfAscent: null,
      paceFit: 'scaled',
      paceRuns: 6,
      secondsPer100MetersOfAscent: null,
    },
  }),
  fewRuns: racePlan({ suggested: null, runner: publishedRunner }),
  tooFast: racePlan({ estimate: estimate({ intensity: 118 }) }),
  noWeight: racePlan({ suggested: null, runner: null, estimate: null }),
}

function yearDay(date: string, index: number, isToday: boolean): YearDay {
  const run = index % 14 === 5 ? 18_400 : index % 7 === 2 ? 8_200 : null
  const gap = index % 29 === 11 ? 'meals' : index % 31 === 17 ? 'watch' : null
  const pending = index % 29 === 11 && index % 2 === 0
  const burned = gap === 'watch' ? null : 2300 + ((index * 37) % 260) + (run ?? 0) / 14
  const eaten = gap === 'meals' ? null : 2150 + ((index * 53) % 520) + (run ?? 0) / 22
  const isComplete = gap === null && !isToday
  return {
    date,
    state: isToday ? 'current' : isComplete ? 'complete' : 'incomplete',
    missing: gap && !pending ? [gap] : [],
    pending,
    eaten: eaten && Math.round(eaten),
    burned: burned && Math.round(burned),
    balance: isComplete && eaten && burned ? Math.round(eaten) - Math.round(burned) : null,
    run: gap === 'watch' ? null : run,
  }
}

function yearView(year: number | null, from: string, to: string, first: string, last: string): YearView {
  const days: YearDay[] = []
  for (let date = first; date <= last; date = addDays(date, 1)) {
    days.push(yearDay(date, days.length, date === '2026-12-22'))
  }
  const complete = days.filter(day => day.balance !== null)
  const average = (side: 'eaten' | 'burned') =>
    Math.round(complete.reduce((sum, day) => sum + day[side]!, 0) / complete.length)
  return {
    year,
    years: [2025, 2026],
    from,
    to,
    days,
    updates: updates(),
    summary: {
      complete: complete.length,
      deficit: complete.filter(day => day.balance! < 0).length,
      surplus: complete.filter(day => day.balance! > 0).length,
      longRuns: days.filter(day => (day.run ?? 0) > 15_000).length,
      gaps: days.filter(day => day.state === 'incomplete' && !day.pending).length,
      averageEaten: average('eaten'),
      averageBurned: average('burned'),
      eatenFromIntervals: 0,
    },
  }
}

export const years = {
  lastMonths: yearView(null, '2026-01-01', '2026-12-31', '2026-01-01', '2026-12-22'),
  acrossYears: yearView(null, '2025-07-01', '2026-06-30', '2025-07-01', '2026-06-18'),
  started: yearView(2025, '2025-01-01', '2025-12-31', '2025-10-14', '2025-12-31'),
  empty: {
    year: null,
    years: [],
    from: '2026-01-01',
    to: '2026-12-31',
    days: [],
    updates: updates(),
    summary: { complete: 0, deficit: 0, surplus: 0, longRuns: 0, gaps: 0, averageEaten: null, averageBurned: null, eatenFromIntervals: 0 },
  } satisfies YearView,
}
