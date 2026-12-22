export const repositoryUrl = 'https://github.com/krystianpetek/BodyStack'

export const paths = {
  home: '/',
  signIn: '/sign-in',
  connections: '/connections',
  days: '/days',
  day: (date: string) => `/days/${date}`,
  months: '/months',
  month: (month: string) => `/months/${month}`,
}
