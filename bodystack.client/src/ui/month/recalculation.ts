import type { RecalculationProgress } from '../../api/contract'

/** A total of 0 means that the work was asked for but the first message has not arrived yet. */
export function isRunning(progress: RecalculationProgress | null): progress is RecalculationProgress {
  return progress !== null && progress.error === null && (progress.total === 0 || progress.done < progress.total)
}
