import type { MonthDay, MonthView } from '../../api/contract'

/** A month is finished when none of its days is today or later. */
export function isMonthFinished({ days }: MonthView): boolean {
  return days.every(day => day.state === 'complete' || day.state === 'incomplete')
}

export function monthBalance({ days }: MonthView): number {
  return days.at(-1)?.runningBalance ?? 0
}

export function hasNoData({ days }: MonthView): boolean {
  return days.every(day => day.eaten === null && day.burned === null)
}

export type MonthDayKind = 'deficit' | 'surplus' | 'even' | 'incomplete' | 'current' | 'pending' | 'future'

export function kindOf(day: MonthDay): MonthDayKind {
  if (day.state === 'future') return 'future'
  if (day.pending) return 'pending'
  if (day.state === 'current') return 'current'
  if (day.balance === null) return 'incomplete'
  if (day.balance === 0) return 'even'
  return day.balance < 0 ? 'deficit' : 'surplus'
}
