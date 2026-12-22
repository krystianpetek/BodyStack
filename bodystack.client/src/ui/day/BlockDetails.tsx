import { useEffect, useRef } from 'react'
import type { DayView, Meal, Workout } from '../../api/contract'
import { addDays, clockTime } from '../shared/dates'
import { Facts, type Fact } from '../shared/Facts'
import { useTexts } from '../texts'
import type { Block } from './dayBlocks'
import styles from './DaySummary.module.css'
import { useDayNames } from './useDayNames'

export function BlockDetails({ day, block }: { day: DayView; block: Block }) {
  const { t, format } = useTexts()
  const { blockName } = useDayNames()
  const { source } = block
  const container = useRef<HTMLDivElement>(null)

  // On a phone the details open below the stacks, often off the screen.
  useEffect(() => {
    container.current?.scrollIntoView?.({ block: 'nearest' })
  }, [block.id])

  return (
    <div ref={container} className={styles.section}>
      <h3>{blockName(source)}</h3>
      {source.kind === 'meal' ? <MealDetails meal={source.meal} eatenKcal={day.eaten?.kcal ?? 0} /> : null}
      {source.kind === 'workout' ? <WorkoutDetails workout={source.workout} date={day.date} /> : null}
      {source.kind === 'movement' ? (
        <Facts facts={[[t('details.outsideWorkouts'), format.kcal(block.kcal)]]} />
      ) : null}
      {source.kind === 'resting' ? (
        <Facts facts={[[t('details.restingSource'), format.kcal(block.kcal)]]} />
      ) : null}
    </div>
  )
}

function MealDetails({ meal, eatenKcal }: { meal: Meal; eatenKcal: number }) {
  const { t, format } = useTexts()
  const facts: Fact[] = [[t('details.energy'), format.kcal(meal.kcal)]]
  if (eatenKcal > 0) facts.push([t('details.share'), format.percent(meal.kcal / eatenKcal)])

  return (
    <>
      <Facts facts={facts} />
      <h4>{t('details.items')}</h4>
      {meal.items.length > 0 ? (
        <Facts facts={meal.items.map(item => [item.name, format.kcal(item.kcal)])} />
      ) : (
        <p>{t('details.noItems')}</p>
      )}
    </>
  )
}

function WorkoutDetails({ workout, date }: { workout: Workout; date: string }) {
  const { t, format } = useTexts()
  const facts: Fact[] = []
  if (workout.distanceMeters) facts.push([t('details.distance'), format.distance(workout.distanceMeters)])
  facts.push([t('details.duration'), format.duration(workout.durationSeconds)])
  if (workout.kcal > 0) facts.push([t('details.energy'), format.kcal(workout.kcal)])
  if (workout.ascentMeters) facts.push([t('details.ascent'), format.meters(workout.ascentMeters)])
  if (workout.avgHeartRate) {
    facts.push([t('details.heartRate'), t('details.beats', { value: format.number(workout.avgHeartRate) })])
  }
  facts.push([t('details.start'), clockTime(workout.startTime)])

  return (
    <>
      <Facts facts={facts} />
      {workout.kcal === 0 ? <p>{t('details.noWorkoutKcal')}</p> : null}
      {crossesMidnight(workout, date) ? <p>{t('details.pastMidnight')}</p> : null}
    </>
  )
}

function crossesMidnight({ startTime, durationSeconds }: Workout, date: string): boolean {
  const startDate = startTime.slice(0, 10)
  if (startDate !== date) return true
  const start = new Date(`${startTime.slice(0, 16)}Z`).getTime()
  const nextMidnight = new Date(`${addDays(date, 1)}T00:00Z`).getTime()
  return start + durationSeconds * 1000 > nextMidnight
}
