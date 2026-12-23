import type { YearDay, YearView } from '../../api/year'
import { addDays, addMonths } from '../shared/dates'

export type YearFilter = 'all' | 'deficit' | 'surplus' | 'longRuns' | 'gaps'

export const yearFilters: YearFilter[] = ['all', 'deficit', 'surplus', 'longRuns', 'gaps']

/** The server counts long runs with the same limit. */
const longRunMeters = 15_000

export function isLongRun(day: YearDay): boolean {
  return day.run !== null && day.run > longRunMeters
}

export function matches(day: YearDay, filter: YearFilter): boolean {
  switch (filter) {
    case 'all':
      return true
    case 'deficit':
      return day.balance !== null && day.balance < 0
    case 'surplus':
      return day.balance !== null && day.balance > 0
    case 'longRuns':
      return isLongRun(day)
    case 'gaps':
      return day.state === 'incomplete' && !day.pending
  }
}


export interface YearMonth {
  /** Such as "2026-05". */
  month: string
  /** One entry for every day of the month. Null before the first data and after today. */
  days: (YearDay | null)[]
}

export function yearMonths({ from, to, days }: Pick<YearView, 'from' | 'to' | 'days'>): YearMonth[] {
  const byDate = new Map(days.map(day => [day.date, day]))
  const months: YearMonth[] = []
  for (let month = from.slice(0, 7); month <= to.slice(0, 7); month = addMonths(month, 1)) {
    const dates: (YearDay | null)[] = []
    for (let date = `${month}-01`; date.startsWith(month); date = addDays(date, 1)) {
      dates.push(byDate.get(date) ?? null)
    }
    months.push({ month, days: dates })
  }
  return months
}

/** The top of the scale, which starts at zero, so the stacks can be compared honestly. */
export function highestStack(days: YearDay[]): number {
  return Math.max(3000, ...days.map(day => Math.max(day.eaten ?? 0, day.burned ?? 0)))
}

/** Only some days of the month get a number, so the numbers do not crowd the picture. */
export function isNumbered(day: number): boolean {
  return day === 1 || day % 5 === 0
}
