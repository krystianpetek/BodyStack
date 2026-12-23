import type { WatchCheck, WatchLinePoint } from '../../api/contract'
import { parseDate } from '../shared/dates'
import { useTexts } from '../texts'
import styles from './check.module.css'
import { scaleOf } from './scale'

interface Props {
  check: WatchCheck
  isCorrected: boolean
}

/** Labels closer than this share of the height would touch. */
const labelRoom = 0.09

/** The weights, the line through them, and where the watch says the weight should have gone. */
export function WatchChart({ check, isCorrected }: Props) {
  const { t, format } = useTexts()
  const { from, to, weights, trendStart, trendEnd } = check
  const line = check.line.map(point => ({ ...point, kg: (isCorrected && point.byCorrectedWatch) || point.byWatch }))
  const hasTrend = trendStart !== null && trendEnd !== null

  // Both lines take part, so the axis stays when the correction is switched.
  const scale = scaleOf([
    ...weights.map(weight => weight.kg),
    ...check.line.flatMap(point => [point.byWatch, point.byCorrectedWatch ?? point.byWatch]),
    ...(hasTrend ? [trendStart, trendEnd] : []),
  ])
  const x = (date: string) => ((time(date) - time(from)) / (time(to) - time(from))) * 100
  const y = (kg: number) => (1 - scale.at(kg)) * 100

  const lineName = t(isCorrected ? 'watch.corrected' : 'watch.byWatch')
  const lineEnd = line.at(-1)?.kg
  const labels = placeLabels([
    ...(hasTrend ? [{ name: t('watch.trend'), at: y(trendEnd) / 100 }] : []),
    ...(lineEnd === undefined ? [] : [{ name: lineName, at: y(lineEnd) / 100 }]),
  ])
  const description = [
    `${t('watch.chart')}.`,
    hasTrend && t('watch.summary', { start: format.kilograms(trendStart), end: format.kilograms(trendEnd) }),
    lineEnd !== undefined &&
      t(isCorrected ? 'watch.summaryCorrected' : 'watch.summaryWatch', { end: format.kilograms(lineEnd) }),
  ]
    .filter(Boolean)
    .join(' ')

  return (
    <>
      <ul className={styles.legend} aria-hidden="true">
        <li>
          <span className={styles.keyAfter} />
          {t('watch.weighings')}
        </li>
        {hasTrend ? (
          <li>
            <span className={styles.keyTrend} />
            {t('watch.trend')}
          </li>
        ) : null}
        {line.length > 0 ? (
          <li>
            <span className={styles.keyWatch} />
            {lineName}
          </li>
        ) : null}
      </ul>
      <div className={styles.weightChart} role="img" aria-label={description}>
        {scale.ticks.map(tick => (
          <div key={tick} className={styles.gridLine} style={{ top: `${y(tick)}%` }}>
            <span>{format.kilograms(tick, Number.isInteger(scale.ticks[1] - scale.ticks[0]) ? 0 : 1)}</span>
          </div>
        ))}
        <svg width="100%" height="100%" className={styles.plot}>
          <g className={styles.dotsAfter}>
            {weights.map(({ date, kg }) => (
              <circle key={date} cx={`${x(date)}%`} cy={`${y(kg)}%`} r="4">
                <title>{`${format.fullDate(date)}: ${format.kilograms(kg, 2)}`}</title>
              </circle>
            ))}
          </g>
          <svg viewBox="0 0 100 100" preserveAspectRatio="none" width="100%" height="100%">
            {hasTrend ? (
              <path className={styles.trendLine} d={`M0 ${y(trendStart)}L100 ${y(trendEnd)}`} vectorEffect="non-scaling-stroke" />
            ) : null}
            <path className={styles.watchLine} d={pathOf(line, true)} vectorEffect="non-scaling-stroke" />
            <path className={`${styles.watchLine} ${styles.guessed}`} d={pathOf(line, false)} vectorEffect="non-scaling-stroke" />
          </svg>
        </svg>
        {labels.map(({ name, at }) => (
          <span key={name} className={styles.lineLabel} style={{ top: `${at * 100}%` }}>
            {name}
          </span>
        ))}
        <span className={styles.firstDay}>{format.dayAndMonth(from)}</span>
        <span className={styles.lastDay}>{format.dayAndMonth(to)}</span>
      </div>
      {line.some(point => !point.isKnown) ? <p className={styles.note}>{t('watch.guessed')}</p> : null}
    </>
  )

  /** Every piece leads from the point before to one that is known, or to one that is not. */
  function pathOf(points: (WatchLinePoint & { kg: number })[], isKnown: boolean): string {
    return points
      .map((point, index) => {
        const previous = points[index - 1]
        if (!previous || point.isKnown !== isKnown) return ''
        const start = index > 1 && previous.isKnown === isKnown ? '' : `M${x(previous.date)} ${y(previous.kg)}`
        return `${start}L${x(point.date)} ${y(point.kg)}`
      })
      .join('')
  }
}

function time(date: string): number {
  return parseDate(date).getTime()
}

/** Moves two labels apart when their lines end next to each other. */
function placeLabels(labels: { name: string; at: number }[]) {
  const [first, second] = labels
  if (!second || Math.abs(first.at - second.at) >= labelRoom) return labels
  const middle = (first.at + second.at) / 2
  const isFirstAbove = first.at <= second.at
  return [
    { ...first, at: middle + (isFirstAbove ? -labelRoom : labelRoom) / 2 },
    { ...second, at: middle + (isFirstAbove ? labelRoom : -labelRoom) / 2 },
  ]
}
