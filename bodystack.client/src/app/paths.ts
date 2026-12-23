export const repositoryUrl = 'https://github.com/krystianpetek/BodyStack'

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
  check: '/check',
  question: ({ cause, effect }: NightQuestion) => `/check/${slugOf(cause)}/${slugOf(effect)}`,
  watch: '/check/watch',
  watchPeriod: (weeks: number) => `/check/watch/${weeks}`,
}
