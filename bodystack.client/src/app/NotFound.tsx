import { Link } from 'react-router-dom'
import styles from '../ui/account/account.module.css'
import shared from '../ui/shared/shared.module.css'
import { useTexts } from '../ui/texts'
import { paths } from './paths'
import { usePageTitle } from './usePageTitle'

export function NotFound() {
  const { t } = useTexts()
  usePageTitle(t('notFound.title'))

  return (
    <>
      <h1 className={styles.title}>{t('notFound.title')}</h1>
      <p className={styles.help}>{t('notFound.help')}</p>
      <Link className={shared.primary} to={paths.days}>
        {t('notFound.today')}
      </Link>
    </>
  )
}
