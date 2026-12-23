import type { ReactElement } from 'react'
import type { Race, RacePlanView } from '../../api/races'
import type { YearView } from '../../api/year'
import { NewRacePage } from '../race/NewRacePage'
import { PlannedRaces } from '../race/PlannedRaces'
import { NoRace, RacePage, type Sending } from '../race/RacePage'
import type { Loadable } from '../shared/loadable'
import { YearPage } from '../year/YearPage'
import { demo, failed, ignore, inApp, person, ready } from './inApp'
import { plannedRaces, racePlan, racePlans, races, years } from './raceAndYearFixtures'

const idle: Sending = { isSending: false, problem: null }

const planned = (
  <PlannedRaces
    planned={plannedRaces}
    races={[races.withoutFile, races.mountains]}
    deciding={idle}
    onSetRace={ignore}
    onUseDate={ignore}
  />
)

function race(
  view: Loadable<RacePlanView>,
  changes: { race?: Race; isDemo?: boolean; saving?: Sending; weighing?: Sending; withPlanned?: boolean } = {},
) {
  const { race: shown = races.mountains, isDemo = false, saving = idle, weighing = idle, withPlanned = false } = changes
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
    >
      {withPlanned ? planned : null}
    </RacePage>,
    isDemo ? demo : person,
  )
}

function newRace(changes: Partial<Parameters<typeof NewRacePage>[0]> = {}) {
  return inApp(<NewRacePage adding={idle} onAdd={ignore} route={null} reading={idle} onRead={ignore} {...changes} />, person)
}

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
  'race-planned': race(ready(racePlan({ targetSeconds: 9_900 })), { withPlanned: true }),
  'race-none': inApp(<NoRace />, person),
  'race-none-planned': inApp(<NoRace>{planned}</NoRace>, person),
  'race-new-from-planned': newRace({ planned: plannedRaces[2] }),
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
  'year-eaten-elsewhere': year({
    status: 'ready',
    data: { ...years.lastMonths, summary: { ...years.lastMonths.summary, eatenFromIntervals: 12 } },
  }),
  'year-across-years': year({ status: 'ready', data: years.acrossYears }),
  'year-started-late': year({ status: 'ready', data: years.started }, 2025),
  'year-empty': year({ status: 'ready', data: years.empty }),
  'year-demo': year({ status: 'ready', data: years.lastMonths }, null, demo),
  'year-loading': year({ status: 'loading' }),
  'year-error': year(failed('network_error')),
}
