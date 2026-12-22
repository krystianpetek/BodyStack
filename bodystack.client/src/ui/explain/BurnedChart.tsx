import { useMemo } from 'react'
import type { Burned } from '../../api/contract'
import { useDayNames } from '../day/useDayNames'
import { useTexts } from '../texts'
import { burnedChart } from './burnedChartData'
import styles from './explain.module.css'

export type ChartStep = 'samples' | 'workouts' | 'overlap' | 'result'

/** Energy through the day. The words above it and the buttons below say everything it shows. */
export function BurnedChart({ burned, step }: { burned: Burned; step: ChartStep }) {
  const { t, format } = useTexts()
  const { workoutName } = useDayNames()
  const chart = useMemo(() => burnedChart(burned), [burned])
  const { seconds, peak, restingHeight } = chart
  const showsWorkouts = step !== 'samples'
  const share = (at: number) => `${(at / seconds) * 100}%`

  return (
    <div className={styles.chart} role="img" aria-label={t(`explain.burned.chart.${step}`)} data-step={step}>
      <div className={styles.labels}>
        {chart.workouts.map(block => {
          const workout = burned.workouts.find(({ id }) => id === block.id)!
          const isOnTheRight = block.at > seconds / 2
          return (
            <p
              key={block.id}
              hidden={!showsWorkouts}
              style={
                isOnTheRight
                  ? { justifySelf: 'end', marginRight: share(seconds - block.at - block.seconds) }
                  : { marginLeft: share(block.at) }
              }
            >
              {workoutName(workout)} {format.number(workout.kcal)}
            </p>
          )
        })}
      </div>
      <svg viewBox={`0 0 ${seconds} ${peak + restingHeight}`} preserveAspectRatio="none">
        {chart.workouts.map(({ id, at, seconds: length, height }) => (
          <rect key={id} className={styles.workoutBlock} x={at} width={length} y={peak - height} height={height} />
        ))}
        {chart.bars.map(({ at, seconds: length, outside, during }) => {
          const place = { x: at + length * 0.1, width: length * 0.8 }
          return (
            <g key={at}>
              {outside > 0 ? (
                <rect className={styles.outside} {...place} y={peak - outside} height={outside} />
              ) : null}
              {during > 0 ? (
                <rect className={styles.during} {...place} y={peak - outside - during} height={during} />
              ) : null}
            </g>
          )
        })}
        {chart.resting.map(({ at, seconds: length }) => (
          <rect key={at} className={styles.restingBand} x={at} width={length} y={peak} height={restingHeight} />
        ))}
        <line className={styles.axis} x1={0} x2={seconds} y1={peak} y2={peak} />
      </svg>
      <div className={styles.ticks}>
        {chart.ticks.map(({ at, hour }) => (
          <span key={hour} style={{ left: share(at) }}>
            {hour}:00
          </span>
        ))}
      </div>
    </div>
  )
}
