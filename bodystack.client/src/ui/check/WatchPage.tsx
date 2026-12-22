import { useId, useState, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { watchPeriods, type WatchCheck } from '../../api/contract'
import { paths } from '../../app/paths'
import { watchSentence } from '../sentences/checkSentence'
import type { Loadable } from '../shared/loadable'
import { ProblemMessage } from '../shared/ProblemMessage'
import { useTexts } from '../texts'
import { Answer } from './Answer'
import styles from './check.module.css'
import { CheckHeading } from './CheckHeading'
import { WatchChart } from './WatchChart'

interface Props {
  weeks: number
  check: Loadable<WatchCheck>
  /** The answer on the screen is still the one for the previous period. */
  isUpdating?: boolean
  /** The weights, which are there also when the check is not. */
  children: ReactNode
}

export function WatchPage({ weeks, check, isUpdating = false, children }: Props) {
  const { t } = useTexts()

  return (
    <>
      <CheckHeading part="watch" />
      <nav className={styles.periods} aria-label={t('watch.period')}>
        {watchPeriods.map(period => (
          <Link key={period} to={paths.watchPeriod(period)} aria-current={period === weeks ? 'page' : undefined}>
            {t('watch.weeks', { weeks: period })}
          </Link>
        ))}
      </nav>
      {check.status === 'loading' ? (
        <>
          <p role="status">{t('watch.loading')}</p>
          <div className={styles.skeleton} />
        </>
      ) : null}
      {check.status === 'failed' ? <ProblemMessage problem={check.problem} onRetry={check.onRetry} /> : null}
      {check.status === 'ready' ? (
        <div className={isUpdating ? styles.updating : undefined} aria-busy={isUpdating}>
          <Result check={check.data} />
        </div>
      ) : null}
      {children}
    </>
  )
}

function Result({ check }: { check: WatchCheck }) {
  const { t, format, language } = useTexts()
  const [wantsCorrection, setWantsCorrection] = useState(false)
  const headingId = useId()
  const canCorrect = check.answer === 'difference'
  const isCorrected = canCorrect && wantsCorrection
  const hasEstimate = check.watchKcal !== null

  return (
    <>
      <Answer sentence={watchSentence(check, language)} />
      {hasEstimate ? <p className={styles.sameSignal}>{t('watch.sameSignal')}</p> : null}
      {canCorrect ? (
        <div className={styles.correction}>
          <button type="button" aria-pressed={isCorrected} onClick={() => setWantsCorrection(!wantsCorrection)}>
            {t('watch.correct')}
          </button>
          <p>{t('watch.correctHelp')}</p>
        </div>
      ) : null}
      {check.weights.length > 0 ? (
        <>
          <WatchChart check={check} isCorrected={isCorrected} />
          <WatchTable check={check} />
        </>
      ) : null}
      {hasEstimate ? (
        <section className={styles.explanation} aria-labelledby={headingId}>
          <h2 id={headingId}>{t('watch.howTitle')}</h2>
          <div className={styles.columns}>
            <p>{t('watch.how', { days: format.number(check.completeDays), all: format.number(check.days) })}</p>
            <p>{t('watch.uncertainty')}</p>
          </div>
        </section>
      ) : null}
    </>
  )
}

function WatchTable({ check }: { check: WatchCheck }) {
  const { t, format } = useTexts()
  const weights = new Map(check.weights.map(({ date, kg }) => [date, kg]))
  const points = new Map(check.line.map(point => [point.date, point]))
  const isCorrectable = check.answer === 'difference'
  const dates = [...new Set([...weights.keys(), ...points.keys()])].sort().reverse()
  const cell = (kg: number | null | undefined) => (kg == null ? t('watch.none') : format.kilograms(kg))

  return (
    <details className={styles.table}>
      <summary>{t('watch.table')}</summary>
      <div className={styles.scroll} tabIndex={0} role="region" aria-label={t('watch.table')}>
        <table>
          <thead>
            <tr>
              <th scope="col">{t('watch.date')}</th>
              <th scope="col">{t('watch.weight')}</th>
              {points.size > 0 ? <th scope="col">{t('watch.byWatch')}</th> : null}
              {isCorrectable ? <th scope="col">{t('watch.corrected')}</th> : null}
            </tr>
          </thead>
          <tbody>
            {dates.map(date => (
              <tr key={date}>
                <th scope="row">{format.dayAndMonth(date)}</th>
                <td>{cell(weights.get(date))}</td>
                {points.size > 0 ? <td>{cell(points.get(date)?.byWatch)}</td> : null}
                {isCorrectable ? <td>{cell(points.get(date)?.byCorrectedWatch)}</td> : null}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </details>
  )
}
