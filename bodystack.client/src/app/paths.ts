export const repositoryUrl = 'https://github.com/krystianpetek/BodyStack'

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
  race: (id: string) => `/races/${id}`,
}
