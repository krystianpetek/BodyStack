import type { ReactNode } from 'react'
import { Link, NavLink } from 'react-router-dom'
import type { Account } from '../contract'
import { paths } from '../paths'
import { useTexts } from '../texts'
import '../theme.css'
import styles from './AppShell.module.css'
import { Settings } from './Settings'

interface Props {
  /** Null when nobody is signed in. */
  account: Account | null
  onSignOut: () => void
  children: ReactNode
}

/** The frame around every screen except the landing page. */
export function AppShell({ account, onSignOut, children }: Props) {
  const { t } = useTexts()
  const isOwnAccount = account !== null && !account.isDemo

  return (
    <div className="bodystack">
      <div className={styles.page}>
        <a className={styles.skip} href="#content">
          {t('nav.skip')}
        </a>
        <header className={styles.header}>
          <Link className={styles.logo} to={paths.home}>
            BodyStack
          </Link>
          {account ? (
            <nav aria-label={t('nav.label')}>
              <NavLink to={paths.days}>{t('nav.day')}</NavLink>
              <NavLink to={paths.months}>{t('nav.month')}</NavLink>
              {isOwnAccount ? <NavLink to={paths.connections}>{t('nav.connections')}</NavLink> : null}
            </nav>
          ) : null}
          {isOwnAccount ? (
            <button type="button" className={`${styles.right} ${styles.signOut}`} onClick={onSignOut}>
              {t('nav.signOut')}
            </button>
          ) : (
            <NavLink className={styles.right} to={paths.signIn}>
              {t('nav.signIn')}
            </NavLink>
          )}
          {account?.isDemo ? <p className={styles.demo}>{t('nav.demo')}</p> : null}
        </header>
        <main id="content" className={styles.main} tabIndex={-1}>
          {children}
        </main>
        <footer className={styles.footer}>
          <p>{t('common.disclaimer')}</p>
          <Settings />
        </footer>
      </div>
    </div>
  )
}
