import { paths } from './paths'

export interface NavigationEntry {
  to: string
  /** Its text is under `nav` in the texts of both languages. */
  name: 'day' | 'month' | 'year' | 'check' | 'race'
}

/**
 * The main navigation, in this order: day, month, year, check, race. A screen that is ready is added here and as a
 * route in `App.tsx`. The texts are already there, and all five fit a phone 360 px wide.
 */
export const navigation: NavigationEntry[] = [
  { to: paths.days, name: 'day' },
  { to: paths.months, name: 'month' },
  { to: paths.years, name: 'year' },
  { to: paths.check, name: 'check' },
  { to: paths.races, name: 'race' },
]
