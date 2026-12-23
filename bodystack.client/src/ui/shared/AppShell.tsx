import type { ReactNode } from 'react'
import { Link, NavLink } from 'react-router-dom'
import type { Account } from '../../api/contract'
import { navigation, type NavigationEntry } from '../../app/navigation'
import { paths } from '../../app/paths'
import { useTexts } from '../texts'
import styles from './AppShell.module.css'
import { Settings } from './Settings'
import shared from './shared.module.css'

interface Props {
  /** Null when nobody is signed in. */
  account: Account | null
  onSignOut?: () => void
  /** Only the preview page shows others, to check the ones that are still to come. */
  entries?: NavigationEntry[]
  children: ReactNode
}

/** The frame around every screen except the landing page. */
export function AppShell({ account, onSignOut, entries = navigation, children }: Props) {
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
              {entries.map(({ to, name }) => (
                <NavLink key={name} to={to}>
                  {t(`nav.${name}`)}
                </NavLink>
              ))}
            </nav>
          ) : null}
          <div className={styles.account}>
            {isOwnAccount ? (
              <>
                <NavLink to={paths.connections}>{t('nav.connections')}</NavLink>
                <button type="button" className={styles.signOut} onClick={onSignOut}>
                  {t('nav.signOut')}
                </button>
              </>
            ) : (
              <NavLink to={paths.signIn}>{t('nav.signIn')}</NavLink>
            )}
          </div>
        </header>
        <main id="content" className={styles.main} tabIndex={-1}>
          {children}
        </main>
        <footer className={styles.footer}>
          {account?.isDemo ? (
            <p className={styles.sampleData}>
              {t('common.sampleData')}{' '}
              <button type="button" className={shared.secondary} onClick={onSignOut}>
                {t('common.leaveDemo')}
              </button>
            </p>
          ) : null}
          <p>{t('common.disclaimer')}</p>
          <Settings />
        </footer>
      </div>
    </div>
  )
}
