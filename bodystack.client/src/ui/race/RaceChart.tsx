import type { Estimate, Race } from '../../api/races'
import { approximateGrams } from '../sentences/raceSentence'
import { useTexts } from '../texts'
import styles from './RaceChart.module.css'
import { kilometerMarks, profileArea, raceChart } from './chartLines'

const mostLabelledGels = 6

/** The carbohydrate store from the start to the finish, above the profile of the route. */
export function RaceChart({ race, estimate }: { race: Race; estimate: Estimate }) {
  const { t, format } = useTexts()
  const kilometers = race.distanceMeters / 1000
  const chart = raceChart(estimate, kilometers, race.heights !== null)
  const { value } = estimate.store
  const grams = (amount: number) => approximateGrams(amount, format)

  return (
    <figure className={styles.figure}>
      <div
        className={styles.chart}
        role="img"
        aria-label={t('race.chart.label', {
          start: grams(estimate.start.value),
          half: grams(value[Math.floor(value.length / 2)]),
          finish: grams(estimate.finish.value),
        })}
      >
        <svg viewBox="0 0 100 100" preserveAspectRatio="none">
          {race.heights ? <path className={styles.profile} d={profileArea(race.heights, 68, 100)} /> : null}
          <path className={styles.zero} d={`M0 ${chart.bottom}H100`} />
          <path className={styles.band} d={chart.band} />
          <path className={styles.store} d={chart.store} />
          {chart.low ? <path className={styles.storeLow} d={chart.low} /> : null}
          {chart.lowLeft === null ? null : <path className={styles.lowMark} d={`M${chart.lowLeft} ${chart.lowTop}V100`} />}
        </svg>
        <span className={styles.start} style={{ top: `${chart.startTop}%` }}>
          {t('race.chart.start', { grams: grams(estimate.start.value) })}
        </span>
        <span className={styles.finish} style={{ top: `${chart.finishTop}%` }}>
          {t('race.chart.finish', { grams: grams(estimate.finish.value) })}
        </span>
        {chart.gels.map(({ left, top }, index) => (
          <span key={index} className={styles.gel} style={{ left: `${left}%`, top: `${top}%` }}>
            {chart.gels.length <= mostLabelledGels ? <span>{t('race.chart.gel')}</span> : null}
          </span>
        ))}
        {chart.lowLeft === null ? null : (
          <span
            className={`${styles.low} ${chart.lowLeft > 50 ? styles.before : ''}`}
            style={{ left: `${chart.lowLeft}%`, top: `${chart.bottom}%` }}
          >
            {t('race.chart.low')}
          </span>
        )}
      </div>
      <div className={styles.marks} aria-hidden="true">
        {kilometerMarks(kilometers).map(mark => (
          <span
            key={mark}
            className={mark / kilometers > 0.94 ? styles.atEnd : undefined}
            style={{ left: `${(mark / kilometers) * 100}%` }}
          >
            {format.kilometers(mark)}
          </span>
        ))}
      </div>
      <figcaption>
        {t('race.chart.legend')}{' '}
        {race.heights
          ? t('race.chart.heights', {
              low: format.meters(Math.min(...race.heights)),
              high: format.meters(Math.max(...race.heights)),
            })
          : t('race.chart.noHeights')}
      </figcaption>
    </figure>
  )
}

/** Only the route, to check a file before it is added. */
export function RouteProfile({ heights, label }: { heights: number[]; label: string }) {
  return (
    <svg className={styles.route} viewBox="0 0 100 100" preserveAspectRatio="none" role="img" aria-label={label}>
      <path className={styles.profile} d={profileArea(heights, 5, 100)} />
    </svg>
  )
}
