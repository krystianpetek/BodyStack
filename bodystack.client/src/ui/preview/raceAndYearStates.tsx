import type { ReactElement } from 'react'
import type { Account } from '../../api/contract'
import type { Race, RacePlanView } from '../../api/races'
import type { YearView } from '../../api/year'
import { NewRacePage } from '../race/NewRacePage'
import { NoRace, RacePage, type Sending } from '../race/RacePage'
import { AppShell } from '../shared/AppShell'
import type { Loadable } from '../shared/loadable'
import { YearPage } from '../year/YearPage'
import { racePlans, races, years } from './raceAndYearFixtures'

const ignore = () => {}
const idle: Sending = { isSending: false, problem: null }
const person: Account = { email: 'ola@example.com', isDemo: false, today: '2026-12-22' }
const demo: Account = { email: 'demo@example.com', isDemo: true, today: '2026-12-22' }

const failed = (code: string) => ({ status: 'failed', problem: { code }, onRetry: ignore }) as const

function inApp(content: ReactElement, account = person) {
  return (
    <AppShell account={account} onSignOut={ignore}>
      {content}
    </AppShell>
  )
}

function race(
  view: Loadable<RacePlanView>,
  changes: { race?: Race; isDemo?: boolean; saving?: Sending; weighing?: Sending } = {},
) {
  const { race: shown = races.mountains, isDemo = false, saving = idle, weighing = idle } = changes
  return inApp(
    <RacePage
      races={isDemo ? [shown] : [races.withoutFile, races.mountains]}
      race={shown}
      today="2026-12-22"
      isDemo={isDemo}
      view={view}
      tried={{}}
      onTry={ignore}
      onChoose={ignore}
      saving={saving}
      onSave={ignore}
      deleting={idle}
      onDelete={ignore}
      weighing={weighing}
      onWeigh={ignore}
    />,
    isDemo ? demo : person,
  )
}

function newRace(changes: Partial<Parameters<typeof NewRacePage>[0]> = {}) {
  return inApp(<NewRacePage adding={idle} onAdd={ignore} route={null} reading={idle} onRead={ignore} {...changes} />)
}

const ready = (data: RacePlanView) => ({ status: 'ready', data }) as const

export const raceStates: Record<string, ReactElement> = {
  'race-runs-low': race(ready(racePlans.runsLow)),
  'race-lasts-saved': race(ready(racePlans.lasts)),
  'race-saving': race(ready(racePlans.runsLow), { saving: { isSending: true, problem: null } }),
  'race-not-saved': race(ready(racePlans.runsLow), {
    saving: { isSending: false, problem: { code: 'network_error' } },
  }),
  'race-scaled': race(ready(racePlans.scaled)),
  'race-few-runs': race(ready(racePlans.fewRuns)),
  'race-too-fast': race(ready(racePlans.tooFast)),
  'race-no-weight': race(ready(racePlans.noWeight)),
  'race-without-file': race(ready(racePlans.short), { race: races.withoutFile }),
  'race-demo': race(ready(racePlans.runsLow), { isDemo: true }),
  'race-none': inApp(<NoRace />),
  'race-loading': race({ status: 'loading' }),
  'race-error': race(failed('network_error')),
  'race-new': newRace(),
  'race-new-reading': newRace({ reading: { isSending: true, problem: null } }),
  'race-new-read': newRace({
    route: { distanceMeters: 21_100, ascentMeters: 890, descentMeters: 812, heights: races.mountains.heights },
  }),
  'race-new-refused': newRace({ reading: { isSending: false, problem: { code: 'gpx_unreadable' } } }),
}

function year(view: Loadable<YearView>, shown: number | null = null, account = person) {
  return inApp(<YearPage year={shown} view={view} isDemo={account.isDemo} onSavePicture={ignore} />, account)
}

export const yearStates: Record<string, ReactElement> = {
  year: year({ status: 'ready', data: years.lastMonths }),
  'year-across-years': year({ status: 'ready', data: years.acrossYears }),
  'year-started-late': year({ status: 'ready', data: years.started }, 2025),
  'year-empty': year({ status: 'ready', data: years.empty }),
  'year-demo': year({ status: 'ready', data: years.lastMonths }, null, demo),
  'year-loading': year({ status: 'loading' }),
  'year-error': year(failed('network_error')),
}
