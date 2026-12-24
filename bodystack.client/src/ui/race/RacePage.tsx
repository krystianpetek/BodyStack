import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import type { Problem } from '../../api/contract'
import { isSamePlan, type Race, type RacePlan, type RacePlanView } from '../../api/races'
import { paths } from '../../app/paths'
import { raceSentence } from '../sentences/raceSentence'
import { BusyButton } from '../shared/BusyButton'
import { parseDate } from '../shared/dates'
import { HighlightedText } from '../shared/HighlightedText'
import type { Loadable } from '../shared/loadable'
import { ProblemMessage } from '../shared/ProblemMessage'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import { DeleteRace } from './DeleteRace'
import { PlanControls } from './PlanControls'
import { RaceBasis } from './RaceBasis'
import { RaceChart } from './RaceChart'
import styles from './RacePage.module.css'
import { WeightForm } from './WeightForm'

/** A change that is on its way, or why it failed. */
export interface Sending {
  isSending: boolean
  problem: Problem | null
}

interface Props {
  races: Race[]
  race: Race
  today: string
  isDemo: boolean
  view: Loadable<RacePlanView>
  /** What the person has changed since the plan was saved. */
  tried: Partial<RacePlan>
  onTry: (changes: Partial<RacePlan>) => void
  onChoose: (raceId: string) => void
  saving: Sending
  onSave: (plan: RacePlan) => void
  deleting: Sending
  onDelete: () => void
  weighing: Sending
  onWeigh: (kilograms: number) => void
  /** Races from intervals.icu, if there are any to decide about. */
  children?: ReactNode
}

export function RacePage({
  races,
  race,
  today,
  isDemo,
  view,
  tried,
  onTry,
  onChoose,
  saving,
  onSave,
  deleting,
  onDelete,
  weighing,
  onWeigh,
  children,
}: Props) {
  const { t, format } = useTexts()
  const daysAway = Math.round((parseDate(race.date).getTime() - parseDate(today).getTime()) / 86_400_000)

  return (
    <>
      <div className={shared.pageHeading}>
        <h1>{race.name}</h1>
        {races.length > 1 ? (
          <label className={styles.choice}>
            <span className={shared.visuallyHidden}>{t('race.choose')}</span>
            <select value={race.id} onChange={event => onChoose(event.target.value)}>
              {races.map(({ id, name, date }) => (
                <option key={id} value={id}>
                  {`${name}, ${format.fullDate(date)}`}
                </option>
              ))}
            </select>
          </label>
        ) : null}
        {isDemo ? null : (
          <Link className={shared.secondary} to={paths.newRace}>
            {t('race.add')}
          </Link>
        )}
      </div>
      <p>
        {format.fullDate(race.date)} ({format.daysAway(daysAway)}).{' '}
        {t('race.facts', {
          distance: format.distance(race.distanceMeters),
          ascent: format.meters(race.ascentMeters),
        })}
      </p>

      {view.status === 'loading' ? (
        <div role="status">
          {t('race.loading')}
          <div className={styles.skeleton} aria-hidden="true" />
        </div>
      ) : null}
      {view.status === 'failed' ? <ProblemMessage problem={view.problem} onRetry={view.onRetry} /> : null}
      {view.status === 'ready' ? (
        <>
          {view.data.estimate ? null : <WeightForm {...weighing} onSave={onWeigh} />}
          {view.data.estimate ? <Answer race={race} estimate={view.data.estimate} /> : null}
          <PlanControls view={view.data} tried={tried} onTry={onTry}>
            {isDemo ? (
              <div className={shared.actions}>
                <button type="button" className={shared.primary} disabled>
                  {t('race.save')}
                </button>
                <p>{t('race.sample')}</p>
              </div>
            ) : (
              <SavePlan view={view.data} tried={tried} saving={saving} onSave={onSave} />
            )}
          </PlanControls>
          {view.data.estimate ? <RaceChart race={race} estimate={view.data.estimate} /> : null}
          <RaceBasis view={view.data} />
        </>
      ) : null}
      {children}
      {isDemo ? null : <DeleteRace name={race.name} {...deleting} onDelete={onDelete} />}
    </>
  )
}

function Answer({ race, estimate }: { race: Race; estimate: NonNullable<RacePlanView['estimate']> }) {
  const { language } = useTexts()
  const { title, details } = raceSentence(estimate, race, language)

  return (
    <div className={styles.answer} aria-live="polite">
      <h2>
        <HighlightedText parts={title} />
      </h2>
      <p>{details.join(' ')}</p>
    </div>
  )
}

interface SavePlanProps {
  view: RacePlanView
  tried: Partial<RacePlan>
  saving: Sending
  onSave: (plan: RacePlan) => void
}

function SavePlan({ view, tried, saving, onSave }: SavePlanProps) {
  const { t } = useTexts()
  const plan = { ...view.plan, ...tried }
  const isSaved = view.isSaved && isSamePlan(plan, view.plan)

  return (
    <>
      <div className={shared.actions}>
        {isSaved ? null : (
          <BusyButton isBusy={saving.isSending} busyText={t('race.saving')} onClick={() => onSave(plan)}>
            {t('race.save')}
          </BusyButton>
        )}
        <p role="status">{isSaved ? t('race.saved') : null}</p>
      </div>
      {saving.problem ? <ProblemMessage problem={saving.problem} /> : null}
    </>
  )
}

/** Before the first race is added. */
export function NoRace({ children }: { children?: ReactNode }) {
  const { t } = useTexts()

  return (
    <>
      <div className={shared.pageHeading}>
        <h1>{t('race.title')}</h1>
      </div>
      <div className={styles.empty}>
        <h2>{t('race.none')}</h2>
        <p>{t('race.noneHelp')}</p>
        <Link className={shared.primary} to={paths.newRace}>
          {t('race.add')}
        </Link>
      </div>
      {children}
    </>
  )
}
