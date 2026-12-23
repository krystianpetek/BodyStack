import type { ReactElement } from 'react'
import { raceStates, yearStates } from './raceAndYearStates'
import { ConnectionsPage, type ConnectionRequest } from '../account/ConnectionsPage'
import { SignInPage } from '../account/SignInPage'
import type {
  Account,
  Arrived,
  Connection,
  ConnectionStatus,
  DayView,
  HistoryImport,
  MonthView,
  Problem,
} from '../../api/contract'
import type { NavigationEntry } from '../../app/navigation'
import { paths } from '../../app/paths'
import { DayPage } from '../day/DayPage'
import type { NumberName } from '../explain/numbers'
import { LandingPage } from '../landing/LandingPage'
import type { MonthActionsProps } from '../month/MonthActions'
import { MonthPage } from '../month/MonthPage'
import { AppShell } from '../shared/AppShell'
import type { Loadable } from '../shared/loadable'
import { UpdateLine } from '../shared/UpdateLine'
import { checkStates } from './checkStates'
import { days, historyImports, months, updates } from './fixtures'
import { demo, failed, ignore, inApp, person, ready } from './inApp'

/** What the navigation will look like with every screen that is planned. */
const allEntries: NavigationEntry[] = [
  { to: paths.days, name: 'day' },
  { to: paths.months, name: 'month' },
  { to: paths.years, name: 'year' },
  { to: paths.check, name: 'check' },
  { to: paths.races, name: 'race' },
]

function navigationState(account: Account) {
  return (
    <AppShell account={account} onSignOut={ignore} entries={allEntries}>
      <p>{account.email}</p>
    </AppShell>
  )
}

function connections(
  fitatu: ConnectionStatus,
  suunto: ConnectionStatus,
  intervals: ConnectionStatus = 'disconnected',
  arrived: Arrived[] = [],
  isChecking = false,
): Connection[] {
  return [
    { service: 'fitatu', status: fitatu },
    { service: 'suunto', status: suunto },
    { service: 'intervals', status: intervals, arrived: intervals === 'disconnected' ? null : arrived, isChecking },
  ]
}

function dayState(day: DayView, statuses?: Connection[]) {
  return inApp(
    <DayPage date={day.date} day={ready(day)} connections={statuses} lastDate="2026-12-31" />,
    statuses ? person : demo,
  )
}

/** With the line about newer data, as ordinary accounts have it. */
function withLine(day: DayView) {
  return inApp(
    <>
      <UpdateLine updates={day.updates} onRetry={ignore} />
      <DayPage date={day.date} day={ready(day)} lastDate="2026-12-31" />
    </>,
    person,
  )
}

function explanation(day: DayView, number: NumberName) {
  return inApp(<DayPage date={day.date} day={ready(day)} lastDate="2026-12-31" number={number} />)
}

function monthState(view: MonthView, actions: Partial<MonthActionsProps> = {}) {
  return inApp(
    <MonthPage
      month={view.month}
      view={ready(view)}
      lastMonth="2026-12"
      recalculation={null}
      onRecalculate={ignore}
      onDownloadCsv={ignore}
      csvProblem={null}
      {...actions}
    />,
  )
}

function monthWithout(view: Loadable<MonthView>) {
  return inApp(
    <MonthPage
      month="2026-12"
      view={view}
      lastMonth="2026-12"
      recalculation={null}
      onRecalculate={ignore}
      onDownloadCsv={ignore}
      csvProblem={null}
    />,
  )
}

function progress(done: number, total: number, error: string | null = null) {
  return monthState(months.usual, { recalculation: { month: '2026-12', done, total, error } })
}

function signIn(isSending: boolean, problem: Problem | null = null) {
  return inApp(<SignInPage onSignIn={ignore} isSending={isSending} problem={problem} />, null)
}

function connectionsState(
  loaded: Loadable<Connection[]>,
  request: ConnectionRequest | null = null,
  history: HistoryImport = historyImports.none,
) {
  return inApp(
    <ConnectionsPage
      connections={loaded}
      request={request}
      history={{ history: ready(history), isSending: false, problem: null, onStart: ignore, onStop: ignore }}
      onConnectFitatu={ignore}
      onConnectSuunto={ignore}
      onConnectIntervals={ignore}
      onDisconnect={ignore}
    />,
    person,
  )
}

/** Every state worth checking by eye. Add new ones here. */
export const states: Record<string, ReactElement> = {
  landing: <LandingPage onOpenDemo={ignore} />,
  'landing-opening-demo': <LandingPage onOpenDemo={ignore} isOpeningDemo />,
  'landing-demo-failed': <LandingPage onOpenDemo={ignore} demoProblem={{ code: 'network_error' }} />,

  'day-deficit': dayState(days.deficit),
  'day-surplus': dayState(days.surplus),
  'day-balanced': dayState(days.balanced),
  'day-current': dayState(days.current),
  'day-current-no-meals': dayState(days.currentWithoutMeals),
  'day-current-no-watch': dayState(days.currentWithoutWatch),
  'day-current-nothing': dayState(days.currentWithNothing),
  'day-eaten-elsewhere': dayState(days.eatenElsewhere, connections('expired', 'connected', 'connected')),
  'day-waiting-for-intervals': withLine(days.waitingForIntervals),
  'day-eaten-early': withLine(days.eatenEarly),
  'day-watch-elsewhere': dayState(days.watchElsewhere, connections('connected', 'disconnected', 'connected')),
  'day-explain-eaten-elsewhere': explanation(days.eatenElsewhere, 'eaten'),
  'day-no-meals': dayState(days.withoutMeals),
  'day-no-watch': dayState(days.withoutWatch),
  'day-nothing': dayState(days.withNothing),
  'day-fitatu-disconnected': dayState(days.withoutMeals, connections('disconnected', 'connected')),
  'day-suunto-expired': dayState(days.withoutWatch, connections('connected', 'expired')),
  'day-both-broken': dayState(days.withNothing, connections('expired', 'disconnected')),
  'day-future': dayState(days.future),
  'day-future-with-meals': dayState(days.futureWithMeals),
  'day-no-workout': dayState(days.withoutWorkout),
  'day-several-workouts': dayState(days.severalWorkouts),
  'day-workout-no-distance': dayState(days.workoutWithoutDistance),
  'day-workout-no-kcal': dayState(days.workoutWithoutKcal),
  'day-workout-past-midnight': dayState(days.workoutPastMidnight),
  'day-no-sleep': dayState(days.withoutSleep),
  'day-nap': dayState(days.withNap),
  'day-extreme': dayState(days.extreme),
  'day-big-surplus': dayState(days.bigSurplus),
  'day-tiny-meals': dayState(days.tinyMeals),
  'day-waiting': withLine(days.waiting),
  'day-waiting-for-meals': withLine(days.waitingForMeals),
  'day-waiting-for-watch': withLine(days.waitingForWatch),
  'day-meals-failed': withLine(days.mealsFailed),
  'day-watch-failed': withLine(days.watchFailed),
  'day-both-failed': withLine(days.bothFailed),
  'day-meals-up-to-expiry': withLine(days.mealsUpToExpiry),
  'day-checking-again': withLine({ ...days.deficit, updates: updates({ checking: ['meals'] }) }),
  'day-kept-after-expiry': withLine({ ...days.deficit, updates: updates({ expired: ['meals'] }) }),
  'day-loading': inApp(<DayPage date="2026-12-21" day={{ status: 'loading' }} />),
  'day-network-error': inApp(<DayPage date="2026-12-21" day={failed('network_error')} />),
  'day-signed-out': inApp(<DayPage date="2026-12-21" day={failed('not_signed_in')} />, null),

  'day-explain-eaten': explanation(days.deficit, 'eaten'),
  'day-explain-burned': explanation(days.deficit, 'burned'),
  'day-explain-sleep': explanation(days.deficit, 'sleep'),
  'day-explain-balance': explanation(days.deficit, 'balance'),
  'day-explain-burned-now': explanation(days.current, 'burned'),
  'day-explain-burned-no-workout': explanation(days.withoutWorkout, 'burned'),
  'day-explain-burned-several': explanation(days.severalWorkouts, 'burned'),
  'day-explain-burned-no-kcal': explanation(days.workoutWithoutKcal, 'burned'),
  'day-explain-burned-past-midnight': explanation(days.workoutPastMidnight, 'burned'),
  'day-explain-burned-extreme': explanation(days.extreme, 'burned'),
  'day-explain-burned-missing': explanation(days.withoutWatch, 'burned'),
  'day-explain-eaten-extreme': explanation(days.extreme, 'eaten'),
  'day-explain-sleep-nap': explanation(days.withNap, 'sleep'),
  'day-explain-balance-missing': explanation(days.withoutMeals, 'balance'),

  month: monthState(months.usual),
  'month-finished': monthState(months.finished),
  'month-eaten-elsewhere': monthState(months.eatenElsewhere),
  'month-pending': monthState(months.pending),
  'month-first-day': monthState(months.firstDay),
  'month-extreme': monthState(months.extreme),
  'month-tiny': monthState(months.tiny),
  'month-empty': monthState(months.empty),
  'month-recalculating-start': progress(0, 0),
  'month-recalculating': progress(12, 31),
  'month-recalculated': progress(31, 31),
  'month-recalculation-failed': progress(12, 31, 'service_unavailable'),
  'month-recalculation-limit': monthState(months.usual, {
    startProblem: { code: 'recalculation_limit', retryAfterSeconds: 140 },
  }),
  'month-csv-incomplete': monthState(months.pending, {
    csvProblem: { code: 'month_incomplete', missingDays: ['2026-10-08', '2026-10-09', '2026-10-10'] },
  }),
  'month-loading': monthWithout({ status: 'loading' }),
  'month-unknown-error': monthWithout(failed('something_new')),

  ...checkStates,

  'navigation-demo': navigationState(demo),
  'navigation-own-account': navigationState(person),

  'landing-signed-in': <LandingPage hasOwnAccount onOpenDemo={ignore} />,
  'sign-in': signIn(false),
  'sign-in-sending': signIn(true),
  'sign-in-rejected': signIn(false, { code: 'invalid_credentials' }),
  'sign-in-too-many': signIn(false, { code: 'too_many_attempts' }),

  ...raceStates,
  ...yearStates,

  'connections-connected': connectionsState(ready(connections('connected', 'connected', 'connected', ['weight', 'eaten', 'sleep', 'workouts', 'races']))),
  'connections-intervals-nothing': connectionsState(ready(connections('connected', 'connected', 'connected'))),
  'connections-intervals-checking': connectionsState(ready(connections('connected', 'connected', 'connected', [], true))),
  'connections-disconnected': connectionsState(ready(connections('disconnected', 'disconnected'))),
  'connections-expired': connectionsState(ready(connections('connected', 'expired'))),
  'connections-connecting': connectionsState(ready(connections('disconnected', 'connected')), {
    service: 'fitatu',
    isSending: true,
    problem: null,
  }),
  'connections-rejected': connectionsState(ready(connections('disconnected', 'connected')), {
    service: 'fitatu',
    isSending: false,
    problem: { code: 'connection_rejected' },
  }),
  ...Object.fromEntries(
    Object.entries(historyImports).map(([name, history]) => [
      `connections-history-${name}`,
      connectionsState(ready(connections('connected', 'connected')), null, history),
    ]),
  ),
  'connections-loading': connectionsState({ status: 'loading' }),
  'connections-error': connectionsState(failed('service_unavailable')),
}
