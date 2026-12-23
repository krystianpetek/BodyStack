import { Link } from 'react-router-dom'
import { paths } from '../../app/paths'
import { useTexts } from '../texts'
import styles from './check.module.css'

/** The title and the way to the other part of the page. */
export function CheckHeading({ part }: { part: 'question' | 'watch' }) {
  const { t } = useTexts()

  return (
    <div className={styles.heading}>
      <h1>{t(part === 'question' ? 'check.title' : 'check.watchTitle')}</h1>
      <nav className={styles.parts} aria-label={t('check.parts')}>
        <Link to={paths.check} aria-current={part === 'question' ? 'page' : undefined}>
          {t('check.title')}
        </Link>
        <Link to={paths.watch} aria-current={part === 'watch' ? 'page' : undefined}>
          {t('check.watchTitle')}
        </Link>
      </nav>
    </div>
  )
}
