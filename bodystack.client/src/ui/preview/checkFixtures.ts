import { updates } from './fixtures'
import type {
  LeftOutReason,
  NightCheck,
  NightQuestion,
  WatchCheck,
  Weight,
  WeightPreview,
} from '../../api/contract'
import { addDays } from '../shared/dates'

/** Made-up data for the preview page and the tests. None of it comes from a real person. */

const today = '2026-12-22'

/** Roughly between -2.5 and 2.5, mostly near zero, and the same every time. */
function scatter(seed: number): number {
  const part = (factor: number) => ((seed * factor) % 1) - 0.5
  return (part(0.754877) + part(0.569841) + part(0.236067)) * 1.7
}

interface NightShape {
  usual: number
  spread: number
  change: number
  /** Every how many nights there is one the question is about. */
  every: number
}

function nightCheck(
  question: NightQuestion,
  { usual, spread, change, every }: NightShape,
  result: Pick<NightCheck, 'answer' | 'margin'> & Partial<NightCheck>,
): NightCheck {
  const nights = Array.from({ length: 341 }, (_, index) => {
    const after = index % every === 3 % every
    const value = usual + scatter(index + 1) * spread + (after ? change : 0)
    return { date: addDays(today, index - 340), value: Number(value.toFixed(1)), after }
  })
  const group = (isAfter: boolean) => {
    const values = nights.filter(night => night.after === isAfter).map(night => night.value)
    return { nights: values.length, average: values.reduce((sum, value) => sum + value, 0) / values.length }
  }
  const [after, others] = [group(true), group(false)]
  const leftOut: { reason: LeftOutReason; nights: number }[] = [
    { reason: 'noNight', nights: 12 },
    { reason: 'noMeals', nights: 9 },
    { reason: 'noWatch', nights: 3 },
  ]
  return {
    ...question,
    from: '2025-12-23',
    to: today,
    neededNights: 20,
    questions: 20,
    after,
    others,
    difference: result.answer === 'tooFewNights' ? null : after.average - others.average,
    hardWorkout: null,
    leftOut,
    nights,
    updates: updates(),
    ...result,
  }
}

const nothing: NightCheck = {
  updates: updates(),
  cause: 'hardWorkout',
  effect: 'deepSleep',
  from: '2025-12-23',
  to: today,
  answer: 'tooFewNights',
  neededNights: 20,
  questions: 20,
  after: { nights: 0, average: null },
  others: { nights: 0, average: null },
  difference: null,
  margin: null,
  hardWorkout: null,
  leftOut: [{ reason: 'noNight', nights: 365 }],
  nights: [],
}

export const nightChecks = {
  lowerHrv: nightCheck(
    { cause: 'deficit', effect: 'hrv' },
    { usual: 63, spread: 11, change: -6.5, every: 8 },
    { answer: 'difference', margin: 3.5 },
  ),
  longerSleep: nightCheck(
    { cause: 'hardWorkout', effect: 'sleepLength' },
    { usual: 440, spread: 42, change: 64, every: 7 },
    {
      answer: 'difference',
      margin: 11.4,
      hardWorkout: { measure: 'trainingStressScore', atLeast: 87.2, workouts: 216 },
    },
  ),
  noDifference: nightCheck(
    { cause: 'lateWorkout', effect: 'lowestHeartRate' },
    { usual: 48, spread: 2.6, change: -0.3, every: 9 },
    { answer: 'noDifference', margin: 1.1 },
  ),
  tooFew: nightCheck(
    { cause: 'nap', effect: 'deepSleep' },
    { usual: 84, spread: 16, change: 4, every: 48 },
    { answer: 'tooFewNights', margin: null },
  ),
  nothing,
}

interface WatchShape {
  weeks: number
  watch: number
  body: number
  answer: WatchCheck['answer']
  excessMargin: number
}

function watchCheck({ weeks, watch, body, answer, excessMargin }: WatchShape): WatchCheck {
  const days = weeks * 7
  const from = addDays(today, -days)
  const perDay = -0.012
  const excess = watch / body - 1
  const isGap = (day: number) => day % 23 === 9 || day % 23 === 10
  const line = Array.from({ length: days + 1 }, (_, day) => {
    const trend = 74.6 + perDay * day + Math.sin(day / 6) * 0.12
    return {
      date: addDays(from, day),
      byWatch: trend - ((watch - body) * day) / 7700,
      byCorrectedWatch: answer === 'difference' ? trend : null,
      isKnown: !isGap(day),
    }
  })
  return {
    weeks,
    updates: updates(),
    periods: [3, 8, 12, 16],
    reliableWeeks: 12,
    from,
    to: today,
    answer,
    days,
    completeDays: line.filter(point => point.isKnown).length - 1,
    neededDays: Math.ceil(days / 2),
    neededWeights: weeks * 2,
    watchKcal: watch,
    bodyKcal: body,
    bodyMargin: Math.round(body * excessMargin * 0.95),
    excess,
    excessMargin,
    trendStart: 74.6,
    trendEnd: 74.6 + perDay * days,
    weights: line
      .map(({ date }, day) => ({ date, kg: Number((74.6 + perDay * day + scatter(day + 5) * 0.55).toFixed(1)) }))
      .filter((_, day) => day % 7 !== 4),
    line,
    intervals: { status: 'connected', fetchedAt: '2026-12-22T11:20:00Z' },
  }
}

const tooMuch = watchCheck({ weeks: 12, watch: 2664, body: 2508, answer: 'difference', excessMargin: 0.034 })
const noEstimate = {
  watchKcal: null,
  bodyKcal: null,
  bodyMargin: null,
  excess: null,
  excessMargin: null,
  line: [],
}

export const watchChecks = {
  tooMuch,
  tooLittle: watchCheck({ weeks: 16, watch: 2410, body: 2560, answer: 'difference', excessMargin: 0.031 }),
  agrees: watchCheck({ weeks: 16, watch: 2560, body: 2515, answer: 'noDifference', excessMargin: 0.044 }),
  tooUncertain: watchCheck({ weeks: 12, watch: 2650, body: 2577, answer: 'tooUncertain', excessMargin: 0.12 }),
  // The margin looks small enough, but over so few weeks it cannot be trusted.
  tooShort: watchCheck({ weeks: 8, watch: 2650, body: 2577, answer: 'tooUncertain', excessMargin: 0.046 }),
  tooFewDays: { ...tooMuch, ...noEstimate, answer: 'tooFewDays', completeDays: 31 } satisfies WatchCheck,
  tooFewWeights: {
    ...tooMuch,
    ...noEstimate,
    answer: 'tooFewWeights',
    trendStart: null,
    trendEnd: null,
    weights: tooMuch.weights.slice(-9),
  } satisfies WatchCheck,
  weightsTooClose: {
    ...tooMuch,
    ...noEstimate,
    answer: 'tooFewWeights',
    trendStart: null,
    trendEnd: null,
    weights: tooMuch.weights.slice(-30),
  } satisfies WatchCheck,
  noWeights: {
    ...tooMuch,
    ...noEstimate,
    answer: 'tooFewWeights',
    trendStart: null,
    trendEnd: null,
    weights: [],
    intervals: { status: 'disconnected', fetchedAt: null },
  } satisfies WatchCheck,
}

export const weights: Weight[] = tooMuch.weights.map((weight, index, all) => ({
  ...weight,
  source: index === all.length - 1 ? 'manual' : index === all.length - 4 ? 'file' : 'intervals',
}))

export const weightPreview: WeightPreview = {
  count: 212,
  from: '2026-03-02',
  to: '2026-12-21',
  lowestKg: 73.1,
  highestKg: 76.8,
  newest: weights.slice(-6, -1).reverse(),
  replaced: 4,
  skipped: 2,
  skippedLines: [15, 97],
}
