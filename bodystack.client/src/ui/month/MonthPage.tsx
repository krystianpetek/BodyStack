import { Link } from 'react-router-dom'
import type { MonthView } from '../../api/contract'
import { paths } from '../../app/paths'
import { monthSentence } from '../sentences/monthSentence'
import { addMonths } from '../shared/dates'
import { Facts, type Fact } from '../shared/Facts'
import type { Loadable } from '../shared/loadable'
import { PageHeading } from '../shared/PageHeading'
import { ProblemMessage } from '../shared/ProblemMessage'
import { SentenceView } from '../shared/SentenceView'
import shared from '../shared/shared.module.css'
import { useStoredView } from '../shared/useStoredView'
import { ViewSwitch } from '../shared/ViewSwitch'
import { useTexts } from '../texts'
import { BalanceChart } from './BalanceChart'
import { MonthActions, type MonthActionsProps } from './MonthActions'
import styles from './MonthPage.module.css'
import { EatenElsewhere } from '../shared/EatenElsewhere'
import { hasNoData, isMonthFinished, monthBalance } from './monthSummary'

interface Props extends MonthActionsProps {
  month: string
  view: Loadable<MonthView>
  /** The first month that can be opened, if there is one. */
  firstMonth?: string
  /** The last month that can be opened, usually the current one. */
  lastMonth?: string
  isDemo?: boolean
}

export function MonthPage({
  month,
  view: loadable,
  firstMonth,
  lastMonth,
  isDemo = false,
  ...actions
}: Props) {
  const { t, format } = useTexts()
  const [view, setView] = useStoredView('app', 'picture')
  const isFirst = firstMonth !== undefined && month <= firstMonth
  const isLast = lastMonth !== undefined && month >= lastMonth

  return (
    <>
      <PageHeading
        title={format.month(month)}
        previous={{ label: t('month.previous'), to: isFirst ? null : paths.month(addMonths(month, -1)) }}
        next={{ label: t('month.next'), to: isLast ? null : paths.month(addMonths(month, 1)) }}
      >
        <ViewSwitch view={view} onChange={setView} pictureLabel={t('view.chart')} />
      </PageHeading>

      {loadable.status === 'loading' ? (
        <div role="status">
          {t('month.loading')}
          <div className={styles.skeleton} aria-hidden="true" />
        </div>
      ) : null}
      {loadable.status === 'failed' ? (
        <ProblemMessage problem={loadable.problem} onRetry={loadable.onRetry} />
      ) : null}
      {loadable.status === 'ready' ? (
        <>
          {hasNoData(loadable.data) ? <EmptyMonth isDemo={isDemo} /> : null}
          {!hasNoData(loadable.data) && view === 'picture' ? <MonthPicture view={loadable.data} /> : null}
          {!hasNoData(loadable.data) && view === 'sentence' ? <MonthSentence view={loadable.data} /> : null}
          <EatenElsewhere days={loadable.data.days.filter(day => day.eatenSource === 'intervals').length} />
          <MonthActions {...actions} />
        </>
      ) : null}
    </>
  )
}

function EmptyMonth({ isDemo }: { isDemo: boolean }) {
  const { t } = useTexts()

  return (
    <div className={styles.empty}>
      <h2 className={styles.result}>{t('month.empty')}</h2>
      {/* The demo has its connections already, so its month only waits for the first day. */}
      {isDemo ? null : (
        <>
          <p>{t('month.emptyHelp')}</p>
          <Link className={shared.secondary} to={paths.connections}>
            {t('problems.openConnections')}
          </Link>
        </>
      )}
    </div>
  )
}

function MonthPicture({ view }: { view: MonthView }) {
  const { t, format } = useTexts()
  const amount = format.signedKcal(monthBalance(view))
  const pending = view.days.filter(day => day.pending).length

  return (
    <>
      {view.averages ? (
        <h2 className={styles.result}>
          {isMonthFinished(view)
            ? t('month.balanceWhole', { amount })
            : t('month.balanceSince', { date: format.dayAndMonth(`${view.month}-01`), amount })}
        </h2>
      ) : (
        <>
          <h2 className={styles.result}>{t('month.noBalance')}</h2>
          <p className={styles.explanation}>{t('month.noBalanceHelp')}</p>
        </>
      )}
      <p className={styles.explanation}>{t('month.explanation')}</p>
      {pending > 0 ? (
        <p className={styles.waiting}>{t('month.waiting', { days: format.number(pending) })}</p>
      ) : null}
      <BalanceChart days={view.days} />
    </>
  )
}

function MonthSentence({ view }: { view: MonthView }) {
  const { language } = useTexts()

  return (
    <SentenceView
      key={view.month}
      sentence={monthSentence(view, language)}
      details={{
        eaten: <AverageDetails view={view} side="eaten" />,
        burned: <AverageDetails view={view} side="burned" />,
      }}
    />
  )
}

function AverageDetails({ view, side }: { view: MonthView; side: 'eaten' | 'burned' }) {
  const { t, format } = useTexts()
  const facts: Fact[] = [[t('month.averageOf'), format.number(view.averages?.days ?? 0)]]

  const ordered = view.days
    .filter(day => day.state === 'complete')
    .sort((a, b) => (b[side] ?? 0) - (a[side] ?? 0))
  const highest = ordered.at(0)
  const lowest = ordered.at(-1)
  if (highest && lowest && highest !== lowest) {
    facts.push(
      [t('month.highest', { date: format.dayAndMonth(highest.date) }), format.kcal(highest[side] ?? 0)],
      [t('month.lowest', { date: format.dayAndMonth(lowest.date) }), format.kcal(lowest[side] ?? 0)],
    )
  }

  return <Facts facts={facts} />
}
