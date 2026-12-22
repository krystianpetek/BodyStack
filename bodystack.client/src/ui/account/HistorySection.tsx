import { useId } from 'react'
import type { HistoryImport, Problem } from '../../api/contract'
import { BusyButton } from '../shared/BusyButton'
import { Facts } from '../shared/Facts'
import type { Loadable } from '../shared/loadable'
import { ProblemMessage } from '../shared/ProblemMessage'
import { Progress } from '../shared/Progress'
import { useTexts } from '../texts'
import styles from './account.module.css'

export interface HistoryProps {
  history: Loadable<HistoryImport>
  /** The latest attempt to start or stop. */
  isSending: boolean
  problem: Problem | null
  onStart: () => void
  onStop: () => void
}

/** Fetches everything the services have, back to the first day. */
export function HistorySection({ history, isSending, problem, onStart, onStop }: HistoryProps) {
  const { t } = useTexts()
  const headingId = useId()

  return (
    <section className={`${styles.service} ${styles.history}`} aria-labelledby={headingId}>
      <div className={styles.serviceHeading}>
        <h2 id={headingId}>{t('connections.history.title')}</h2>
      </div>
      {history.status === 'failed' ? <ProblemMessage problem={history.problem} onRetry={history.onRetry} /> : null}
      {history.status === 'ready' ? (
        <>
          <State {...history.data} />
          {problem ? <ProblemMessage problem={problem} /> : null}
          {history.data.status === 'running' ? (
            <BusyButton variant="secondary" isBusy={isSending} busyText={t('connections.history.stopping')} onClick={onStop}>
              {t('connections.history.stop')}
            </BusyButton>
          ) : (
            <BusyButton isBusy={isSending} busyText={t('connections.history.starting')} onClick={onStart}>
              {t(`connections.history.${startNames[history.data.status]}`)}
            </BusyButton>
          )}
        </>
      ) : null}
    </section>
  )
}

const startNames = { none: 'start', stopped: 'resume', failed: 'resume', finished: 'again' } as const

function State(history: HistoryImport) {
  const { t, format } = useTexts()
  const month = history.month && format.month(history.month)
  const day = (date: string | null) => (date ? format.fullDate(date) : t('connections.history.none'))

  switch (history.status) {
    case 'none':
      return (
        <>
          <p>{t('connections.history.help')}</p>
          <p>{t('connections.history.slow')}</p>
        </>
      )
    case 'running':
      return <Running {...history} />
    case 'stopped':
      return <p role="status">{t('connections.history.stopped', { month })}</p>
    case 'failed':
      return (
        <>
          <p role="status">{t('connections.history.failed', { month })}</p>
          {history.error ? <ProblemMessage problem={{ code: history.error }} /> : null}
        </>
      )
    case 'finished':
      return (
        <>
          <p role="status">{t('connections.history.finished')}</p>
          <div className={styles.historyFacts}>
            <Facts
              facts={[
                [t('connections.history.firstWatchDate'), day(history.firstWatchDate)],
                [t('connections.history.firstMealDate'), day(history.firstMealDate)],
              ]}
            />
          </div>
        </>
      )
  }
}

function Running({ month, daysDone, daysTotal, monthsDone, monthsTotal }: HistoryImport) {
  const { t, format } = useTexts()

  return (
    <>
      {/* Only a new month is worth reading aloud. The days change every few seconds. */}
      <p role="status" className={styles.historyMonth}>
        {t('connections.history.running', { month: month && format.month(month) })}
      </p>
      <Progress done={daysDone} total={daysTotal}>
        {t('connections.history.days', { done: daysDone, total: daysTotal })}
      </Progress>
      {monthsTotal === null ? (
        <p>
          {t('connections.history.monthsSoFar', { done: monthsDone })}. {t('connections.history.looking')}
        </p>
      ) : (
        <Progress done={monthsDone} total={monthsTotal}>
          {t('connections.history.months', { done: monthsDone, total: monthsTotal })}
        </Progress>
      )}
      <p>{t('connections.history.slow')}</p>
    </>
  )
}
