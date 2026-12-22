import type { MonthDay } from '../../api/contract'
import { kindOf, type MonthDayKind } from './monthSummary'

/** Keeps a month of tiny balances from looking dramatic. */
const smallestSpan = 500
const mostTickIntervals = 4

export interface ChartDay {
  day: MonthDay
  kind: MonthDayKind
  /** Where the day starts and ends, as a share of the axis: 0 is its lowest value, 1 its highest. */
  start: number
  end: number
}

export interface MonthChartModel {
  days: ChartDay[]
  ticks: { value: number; position: number; isMinor: boolean }[]
}

/** Works out positions for a chart in which every bar starts where the previous day ended. */
export function monthChart(days: MonthDay[]): MonthChartModel {
  const levels = days.map(day => day.runningBalance)
  let low = Math.min(0, ...levels)
  let high = Math.max(0, ...levels)
  if (high - low < smallestSpan) {
    const missing = smallestSpan - (high - low)
    low -= missing / 2
    high += missing / 2
  }
  const position = (value: number) => (value - low) / (high - low)

  const step = tickStep((high - low) / mostTickIntervals)
  const firstTick = Math.ceil(low / step)
  const lastTick = Math.floor(high / step)
  const ticks = Array.from({ length: lastTick - firstTick + 1 }, (_, index) => {
    const multiple = firstTick + index
    return { value: multiple * step, position: position(multiple * step), isMinor: multiple % 2 !== 0 }
  })

  return {
    days: days.map(day => ({
      day,
      kind: kindOf(day),
      start: position(day.runningBalance - (day.balance ?? 0)),
      end: position(day.runningBalance),
    })),
    ticks,
  }
}

/** The smallest of 1, 2, 5, 10, 20, 50… that is not below `minimum`. */
function tickStep(minimum: number): number {
  const magnitude = 10 ** Math.floor(Math.log10(minimum))
  return [1, 2, 5, 10].map(factor => factor * magnitude).find(step => step >= minimum) ?? magnitude * 10
}
