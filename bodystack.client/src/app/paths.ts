import type { NightQuestion } from '../api/contract'
import { slugOf } from './checkAddress'

export const paths = {
  home: '/',
  signIn: '/sign-in',
  connections: '/connections',
  days: '/days',
  day: (date: string) => `/days/${date}`,
  months: '/months',
  month: (month: string) => `/months/${month}`,
  /** The last twelve months. */
  years: '/years',
  year: (year: number | string) => `/years/${year}`,
  /** The next race. */
  races: '/races',
  newRace: '/races/new',
  newRaceFrom: (plannedId: string) => `/races/new?planned=${encodeURIComponent(plannedId)}`,
  race: (id: string) => `/races/${id}`,
  check: '/check',
  question: ({ cause, effect }: NightQuestion) => `/check/${slugOf(cause)}/${slugOf(effect)}`,
  watch: '/check/watch',
  watchPeriod: (weeks: number) => `/check/watch/${weeks}`,
}
