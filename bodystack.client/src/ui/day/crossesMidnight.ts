import type { Workout } from '../../api/contract'
import { addDays } from '../shared/dates'

export function crossesMidnight({ startTime, durationSeconds }: Workout, date: string): boolean {
  const startDate = startTime.slice(0, 10)
  if (startDate !== date) return true
  const start = new Date(`${startTime.slice(0, 16)}Z`).getTime()
  const nextMidnight = new Date(`${addDays(date, 1)}T00:00Z`).getTime()
  return start + durationSeconds * 1000 > nextMidnight
}
