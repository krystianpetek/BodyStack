import type { MissingSide, Workout } from '../../api/contract'
import type { MissingReason } from '../day/missingReason'

/**
 * Everything one language needs to talk about a day or a month.
 * Each language builds whole clauses, because word order, cases and plurals differ too much
 * to be put together from shared pieces.
 *
 * Every method that returns a clause of its own ends it with a full stop.
 */
export interface Wording {
  eaten(amount: string): string
  burned(amount: string): string
  sleep(duration: string): string

  /** `weekday` is 0 for Sunday, as in `Date`. */
  pastDay(weekday: number, phrases: string[]): string
  nothingRecorded(weekday: number): string
  noDataAtAll(weekday: number): string
  missing(side: MissingSide): string
  missingBoth: string
  /** Used when a connection is the reason, or when both sides are missing for different reasons. */
  cause(side: MissingSide, reason: MissingReason): string
  noBalance: string
  noSleep: string

  /** `workouts` is a clause from `workoutsUsed`, or null when there is nothing to add. */
  result(balance: number, amount: string, workouts: string | null): string
  workoutsUsed(workouts: Workout[], amount: string, distance: string | null): string
  workoutsWithoutKcal(count: number): string

  currentDay(time: string | null, energy: string[], sleep: string | null): string
  notYet(side: MissingSide): string
  nothingYet(time: string | null): string
  stillGoing: string

  future: string
  futureMeals(phrase: string): string

  /** `month` is 0 for January, as in `Date`. */
  monthAverage(month: number, isFinished: boolean, eaten: string, burned: string): string
  monthBalance(isFinished: boolean, amount: string): string
  monthWithoutAverage(month: number, isFinished: boolean): string
  incompleteDays(count: number): string
  pendingDays(count: number): string
}
