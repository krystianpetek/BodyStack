import { Link } from 'react-router-dom'
import type { Problem } from '../../api/contract'
import { paths } from '../../app/paths'
import { useTexts } from '../texts'
import { pl } from '../texts/pl'
import styles from './shared.module.css'

interface Props {
  problem: Problem
  /** Leave out when trying again makes no sense, or when the form itself is the way to try again. */
  onRetry?: () => void
}

/** Says what happened and what to do next. */
export function ProblemMessage({ problem, onRetry }: Props) {
  const { t, format } = useTexts()
  const code = problem.code in pl.problems ? problem.code : 'unknown'
  const needsConnection = code === 'connection_missing' || code === 'connection_expired'

  return (
    <div className={styles.problem} role="alert">
      <span className={styles.problemMark} aria-hidden="true">
        !
      </span>
      <p className={styles.problemTitle}>{t(`problems.${code}.title`)}</p>
      <p>
        {problem.missingDays?.length
          ? `${t('problems.month_incomplete.missingDays', { days: format.number(problem.missingDays.length) })} `
          : null}
        {t(`problems.${code}.help`)}
        {problem.retryAfterSeconds
          ? ` ${t('problems.wait', { time: format.wait(problem.retryAfterSeconds) })}`
          : null}
      </p>
      {code === 'not_signed_in' ? (
        <Link className={styles.secondary} to={paths.signIn}>
          {t('nav.signIn')}
        </Link>
      ) : null}
      {needsConnection ? (
        <Link className={styles.secondary} to={paths.connections}>
          {t('problems.openConnections')}
        </Link>
      ) : null}
      {onRetry && code !== 'not_signed_in' ? (
        <button type="button" className={styles.secondary} onClick={onRetry}>
          {t('common.retry')}
        </button>
      ) : null}
    </div>
  )
}
