import type { DayView, Eaten, StandInWorkout } from '../../api/contract'
import { Facts, type Fact } from '../shared/Facts'
import { clockTime } from '../shared/dates'
import { useTexts } from '../texts'
import styles from './DaySummary.module.css'
import { useDayNames } from './useDayNames'

/** Says so when the eaten calories are not from Fitatu. */
export function EatenSourceNote({ eaten }: { eaten: Eaten | null }) {
  const { t } = useTexts()
  return eaten?.source === 'intervals' ? <p className={styles.source}>{t('standIn.eaten')}</p> : null
}

/** What is known about a day without whole data from the watch, and why it gives no balance. */
export function WatchStandIn({ day: { standIn, burned } }: { day: DayView }) {
  const { t, format } = useTexts()
  if (!standIn) return null

  const { night, workouts } = standIn
  const facts: Fact[] = []
  if (night?.seconds) facts.push([t('details.sleep'), format.duration(night.seconds)])
  if (night?.hrv) {
    facts.push([t('connections.arrived.hrv'), t('explain.sleep.milliseconds', { value: format.number(night.hrv) })])
  }
  if (night?.restingHeartRate) {
    facts.push([t('standIn.restingHeartRate'), t('details.beats', { value: format.number(night.restingHeartRate) })])
  }
  const others = workouts.filter(workout => workout.isFromIntervals)
  const own = workouts.filter(workout => !workout.isFromIntervals)

  return (
    <>
      {own.length > 0 ? (
        <section className={styles.section}>
          <h3>{t('standIn.fromWatch')}</h3>
          <Workouts workouts={own} />
          {burned ? null : <p>{t('standIn.noBalance')}</p>}
        </section>
      ) : null}
      {facts.length > 0 || others.length > 0 ? (
        <section className={styles.section}>
          <h3>{t('standIn.title')}</h3>
          <Facts facts={facts} />
          {night?.seconds ? <p>{t('standIn.sleep')}</p> : null}
          <Workouts workouts={others} />
          {burned ? null : <p>{t(others.length > 0 ? 'standIn.workouts' : 'standIn.noBalance')}</p>}
        </section>
      ) : null}
    </>
  )
}

function Workouts({ workouts }: { workouts: StandInWorkout[] }) {
  const { t, format } = useTexts()
  const { workoutName } = useDayNames()

  return workouts.map(workout => {
    const facts: Fact[] = []
    if (workout.distanceMeters) facts.push([t('details.distance'), format.distance(workout.distanceMeters)])
    facts.push([t('details.duration'), format.duration(workout.durationSeconds)])
    if (workout.kcal) facts.push([t('standIn.workoutEnergy'), format.kcal(workout.kcal)])
    if (workout.ascentMeters) facts.push([t('details.ascent'), format.meters(workout.ascentMeters)])
    if (workout.avgHeartRate) {
      facts.push([t('details.heartRate'), t('details.beats', { value: format.number(workout.avgHeartRate) })])
    }
    return (
      <div key={workout.id}>
        <h4>{`${workoutName(workout)}, ${clockTime(workout.startTime)}`}</h4>
        <Facts facts={facts} />
      </div>
    )
  })
}
