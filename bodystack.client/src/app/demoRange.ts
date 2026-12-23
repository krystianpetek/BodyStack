import type { Account } from '../api/contract'
import { addMonths } from '../ui/shared/dates'

/** The demo covers the current month and the twelve before it. Other accounts have no first month. */
export function firstMonthOf({ isDemo, today }: Account): string | undefined {
  return isDemo ? addMonths(today.slice(0, 7), -12) : undefined
}
