import { useId } from 'react'
import type { Problem, RecalculationProgress } from '../../api/contract'
import { BusyButton } from '../shared/BusyButton'
import { ProblemMessage } from '../shared/ProblemMessage'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import styles from './MonthActions.module.css'
import { isRunning } from './recalculation'

export interface MonthActionsProps {
  /** Null before the first recalculation. Use a total of 0 until the first message arrives. */
  recalculation: RecalculationProgress | null
  /** Why the recalculation did not start. */
  startProblem?: Problem | null
  onRecalculate: () => void
  onDownloadCsv: () => void
  csvProblem: Problem | null
}

export function MonthActions({
  recalculation,
  startProblem,
  onRecalculate,
  onDownloadCsv,
  csvProblem,
}: MonthActionsProps) {
  const { t } = useTexts()
  const isBusy = isRunning(recalculation)
  const isFinished = recalculation !== null && recalculation.error === null && !isBusy
  const problem = recalculation?.error ? { code: recalculation.error } : isBusy ? null : startProblem

  return (
    <div className={styles.wrapper}>
      <div className={shared.actions}>
        <BusyButton isBusy={isBusy} busyText={t('month.recalculating')} onClick={onRecalculate}>
          {t('month.recalculate')}
        </BusyButton>
        <button type="button" className={shared.secondary} onClick={onDownloadCsv}>
          {t('month.downloadCsv')}
        </button>
      </div>
      {isBusy ? <Progress {...recalculation} /> : null}
      <p role="status" hidden={!isFinished}>
        {isFinished ? t('month.recalculated') : null}
      </p>
      {problem ? <ProblemMessage problem={problem} onRetry={onRecalculate} /> : null}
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
      <p id={id}>{total === 0 ? t('month.starting') : t('month.progress', { done, total })}</p>
      <progress aria-labelledby={id} max={total || undefined} value={total === 0 ? undefined : done} />
    </div>
  )
}
