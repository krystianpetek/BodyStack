import { Link } from 'react-router-dom'
import type { PlannedRace, Race } from '../../api/races'
import { paths } from '../../app/paths'
import { BusyButton } from '../shared/BusyButton'
import { ProblemMessage } from '../shared/ProblemMessage'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import type { Sending } from './RacePage'
import styles from './RacePage.module.css'

/** What the person can decide about a planned race. Nothing happens to their own races without it. */
export interface PlannedRaceActions {
  /** The planned race is this one of the person's own, or none of them. */
  onSetRace: (plannedId: string, raceId: string | null) => void
  /** Moves the person's own race to the day in intervals.icu. */
  onUseDate: (plannedId: string) => void
  deciding: Sending
}

interface Props extends PlannedRaceActions {
  planned: PlannedRace[]
  /** The person's own races. */
  races: Race[]
}

/** Races from the calendar of intervals.icu that the person has not planned here yet, or that differ from the plan. */
export function PlannedRaces({ planned, races, deciding, ...actions }: Props) {
  const { t } = useTexts()
  const ownOf = (id: string | null) => races.find(race => race.id === id)
  // One that is the same as the person's own is on the page already.
  const shown = planned.filter(race => {
    const own = ownOf(race.raceId)
    return own === undefined || own.date !== race.date
  })
  if (shown.length === 0) return null

  return (
    <section className={styles.planned}>
      <h2>{t('race.planned.title')}</h2>
      <p>{t('race.planned.help')}</p>
      {deciding.problem ? <ProblemMessage problem={deciding.problem} /> : null}
      <ul>
        {shown.map(race => (
          <li key={race.id}>
            <PlannedFacts race={race} />
            <Choices race={race} own={ownOf(race.raceId)} suggested={ownOf(race.suggestedRaceId)} isBusy={deciding.isSending} {...actions} />
          </li>
        ))}
      </ul>
    </section>
  )
}

export function PlannedFacts({ race }: { race: PlannedRace }) {
  const { t, format } = useTexts()
  const facts = [
    format.fullDate(race.date),
    race.distanceMeters ? format.distance(race.distanceMeters) : null,
    race.targetSeconds ? t('race.planned.target', { time: format.finishTime(race.targetSeconds) }) : null,
  ]

  return (
    <>
      <h3>{race.name || t('race.planned.noName')}</h3>
      <p>{facts.filter(Boolean).join(', ')}</p>
    </>
  )
}

interface ChoicesProps extends Omit<PlannedRaceActions, 'deciding'> {
  race: PlannedRace
  own: Race | undefined
  suggested: Race | undefined
  isBusy: boolean
}

function Choices({ race, own, suggested, isBusy, onSetRace, onUseDate }: ChoicesProps) {
  const { t, format } = useTexts()
  const other = (
    <BusyButton variant="secondary" isBusy={isBusy} busyText={t('race.saving')} onClick={() => onSetRace(race.id, null)}>
      {t('race.planned.other')}
    </BusyButton>
  )

  if (own) {
    return (
      <>
        <p>{t('race.planned.moved', { name: own.name, date: format.fullDate(own.date) })}</p>
        <div className={shared.actions}>
          <BusyButton variant="secondary" isBusy={isBusy} busyText={t('race.saving')} onClick={() => onUseDate(race.id)}>
            {t('race.planned.useDate', { date: format.dayAndMonth(race.date) })}
          </BusyButton>
          {other}
        </div>
      </>
    )
  }
  if (suggested) {
    return (
      <>
        <p>{t('race.planned.maybe', { name: suggested.name, date: format.fullDate(suggested.date) })}</p>
        <div className={shared.actions}>
          <BusyButton
            variant="secondary"
            isBusy={isBusy}
            busyText={t('race.saving')}
            onClick={() => onSetRace(race.id, suggested.id)}
          >
            {t('race.planned.same')}
          </BusyButton>
          {other}
        </div>
      </>
    )
  }
  return (
    <Link className={shared.secondary} to={paths.newRaceFrom(race.id)}>
      {t('race.planned.start')}
    </Link>
  )
}
