import { Link } from 'react-router-dom'
import type { Updates } from '../../api/contract'
import { paths } from '../../app/paths'
import { useTexts } from '../texts'
import shared from './shared.module.css'
import styles from './UpdateLine.module.css'

interface Props {
  updates: Updates
  onRetry: () => void
}

/** One quiet line about newer data. Its place is always there, so nothing moves when it comes and goes. */
export function UpdateLine({ updates, onRetry }: Props) {
  const { t } = useTexts()
  const { checking, failed, expired } = updates

  return (
    <div className={styles.line} role="status">
      {checking.length > 0 ? (
        <span>{t('updates.checking')}</span>
      ) : failed.length > 0 ? (
        <>
          <span>{t(`updates.failed.${failed.length > 1 ? 'several' : failed[0]}`)}</span>{' '}
          <button type="button" className={shared.secondary} onClick={onRetry}>
            {t('common.retry')}
          </button>
        </>
      ) : expired.length > 0 ? (
        <>
          <span>{expired[0] === 'intervals' ? t('updates.intervalsExpired') : `${t(`missing.${expired[0]}.expired`)}.`}</span>{' '}
          <Link className={shared.secondary} to={paths.connections}>
            {t('updates.reconnect')}
          </Link>
        </>
      ) : null}
    </div>
  )
}
