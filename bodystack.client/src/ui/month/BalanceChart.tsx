import type { CSSProperties } from 'react'
import { Link } from 'react-router-dom'
import type { MonthDay } from '../../api/contract'
import { paths } from '../../app/paths'
import { parseDate } from '../shared/dates'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import styles from './BalanceChart.module.css'
import { monthChart, type ChartDay } from './monthChart'
import type { MonthDayKind } from './monthSummary'

const signs: Partial<Record<MonthDayKind, string>> = { deficit: '−', surplus: '+', pending: '?' }

/** The running balance. Every bar starts where the previous day ended, and opens its day. */
export function BalanceChart({ days }: { days: MonthDay[] }) {
  const { t, format } = useTexts()
  const chart = monthChart(days)

  return (
    <div className={styles.wrapper}>
      <div className={styles.chart}>
        <div className={styles.grid} aria-hidden="true">
          {chart.ticks.map(({ value, position, isMinor }) => (
            <div
              key={value}
              className={`${styles.line} ${value === 0 ? styles.zero : ''} ${isMinor ? styles.minor : ''}`}
              style={{ '--at': position } as CSSProperties}
            >
              <span className={styles.tick}>{format.signed(value)}</span>
            </div>
          ))}
        </div>
        <ol className={styles.days} aria-label={t('month.chart')}>
          {chart.days.map(chartDay => (
            <Day key={chartDay.day.date} {...chartDay} />
          ))}
        </ol>
      </div>
    </div>
  )
}

function Day({ day, kind, start, end }: ChartDay) {
  const { t, format } = useTexts()
  const hasBar = kind === 'deficit' || kind === 'surplus' || kind === 'even'
  const position = { '--low': Math.min(start, end), '--high': Math.max(start, end) } as CSSProperties

  const description = t(`month.describe.${descriptionKey(day, kind)}`, {
    date: format.fullDay(day.date),
    amount: format.kcal(Math.abs(day.balance ?? 0)),
    running: format.signedKcal(day.runningBalance),
  })

  return (
    <li className={styles.day}>
      <Link to={paths.day(day.date)}>
        <span className={shared.visuallyHidden}>{description}</span>
        <span className={styles.date} aria-hidden="true">
          <span className={styles.dayNumber}>{parseDate(day.date).getUTCDate()}</span>
          <span className={styles.weekday}>{format.shortWeekday(day.date)}</span>
        </span>
        <span className={styles.track} style={position} aria-hidden="true">
          {hasBar ? <span className={`${styles.bar} ${styles[kind]}`} /> : null}
          {!hasBar && kind !== 'future' ? <span className={styles.gap} /> : null}
          {signs[kind] ? (
            <span className={`${styles.sign} ${kind === 'deficit' ? styles.signBelow : styles.signAbove}`}>
              {signs[kind]}
            </span>
          ) : null}
        </span>
        <span className={styles.valueArea} style={position} aria-hidden="true">
          <span className={styles.value}>
            {hasBar ? format.signed(day.balance ?? 0) : null}
            {!hasBar && kind !== 'future' ? t(`month.value.${kind}`) : null}
          </span>
        </span>
      </Link>
    </li>
  )
}

function descriptionKey(day: MonthDay, kind: MonthDayKind): string {
  if (kind !== 'incomplete') return kind
  if (day.missing.length > 1) return 'noData'
  return day.missing[0] === 'meals' ? 'noMeals' : 'noWatch'
}
