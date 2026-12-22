import { useId } from 'react'
import type { Problem, RecalculationProgress } from '../contract'
import { BusyButton } from '../shared/BusyButton'
import { ProblemMessage } from '../shared/ProblemMessage'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import styles from './MonthActions.module.css'

export interface MonthActionsProps {
  /** Null before the first recalculation. Use a total of 0 until the first message arrives. */
  recalculation: RecalculationProgress | null
  onRecalculate: () => void
  onDownloadCsv: () => void
  csvProblem: Problem | null
}

export function MonthActions({ recalculation, onRecalculate, onDownloadCsv, csvProblem }: MonthActionsProps) {
  const { t } = useTexts()
  const isRunning =
    recalculation !== null &&
    recalculation.error === null &&
    (recalculation.total === 0 || recalculation.done < recalculation.total)
  const isFinished = recalculation !== null && recalculation.error === null && !isRunning

  return (
    <div className={styles.wrapper}>
      <div className={shared.actions}>
        <BusyButton isBusy={isRunning} busyText={t('month.recalculating')} onClick={onRecalculate}>
          {t('month.recalculate')}
        </BusyButton>
        <button type="button" className={shared.secondary} onClick={onDownloadCsv}>
          {t('month.downloadCsv')}
        </button>
      </div>
      {isRunning ? <Progress {...recalculation} /> : null}
      <p role="status" hidden={!isFinished}>
        {isFinished ? t('month.recalculated') : null}
      </p>
      {recalculation?.error ? (
        <ProblemMessage problem={{ code: recalculation.error }} onRetry={onRecalculate} />
      ) : null}
      {csvProblem ? (
        <ProblemMessage
          problem={csvProblem}
          onRetry={csvProblem.code === 'month_incomplete' ? undefined : onDownloadCsv}
        />
      ) : null}
    </div>
  )
}

function Progress({ done, total }: RecalculationProgress) {
  const { t } = useTexts()
  const id = useId()

  return (
    <div className={styles.progress}>
      <label htmlFor={id}>{total === 0 ? t('month.starting') : t('month.progress', { done, total })}</label>
      <progress id={id} max={total || undefined} value={total === 0 ? undefined : done} />
    </div>
  )
}
