import { Link } from 'react-router-dom'
import type { Problem } from '../../api/contract'
import { DayPicture } from '../day/DayPicture'
import { DaySentence } from '../day/DaySentence'
import { paths, repositoryUrl } from '../../app/paths'
import { BusyButton } from '../shared/BusyButton'
import { ProblemMessage } from '../shared/ProblemMessage'
import { Settings } from '../shared/Settings'
import shared from '../shared/shared.module.css'
import { useStoredView } from '../shared/useStoredView'
import { ViewSwitch } from '../shared/ViewSwitch'
import { useTexts } from '../texts'
import { exampleDay } from './exampleDay'
import styles from './LandingPage.module.css'

interface Props {
  /** Signed in to an account other than the demo. */
  hasOwnAccount?: boolean
  onOpenDemo: () => void
  isOpeningDemo?: boolean
  demoProblem?: Problem | null
}

export function LandingPage({ hasOwnAccount = false, onOpenDemo, isOpeningDemo = false, demoProblem = null }: Props) {
  const { t } = useTexts()
  const [view, setView] = useStoredView('landing', 'sentence')

  return (
    <div className="bodystack">
      <div className={styles.page}>
        <header className={styles.header}>
          <span className={styles.logo}>BodyStack</span>
          <Settings />
        </header>

        <main>
          <h1 className={styles.title}>{t('landing.title')}</h1>
          <p className={styles.lead}>{t('landing.lead')}</p>
          <div className={shared.actions}>
            {hasOwnAccount ? (
              <Link className={shared.primary} to={paths.days}>
                {t('landing.openDay')}
              </Link>
            ) : (
              <>
                <BusyButton isBusy={isOpeningDemo} busyText={t('landing.openingDemo')} onClick={onOpenDemo}>
                  {t('landing.openDemo')}
                </BusyButton>
                <Link className={shared.secondary} to={paths.signIn}>
                  {t('landing.signIn')}
                </Link>
              </>
            )}
          </div>
          {demoProblem ? (
            <div className={styles.problem}>
              <ProblemMessage problem={demoProblem} onRetry={onOpenDemo} />
            </div>
          ) : null}

          <section className={styles.example} aria-label={t('landing.exampleTitle')}>
            <div className={styles.exampleHeader}>
              <ViewSwitch view={view} onChange={setView} pictureLabel={t('view.stacks')} />
            </div>
            {view === 'picture' ? <DayPicture day={exampleDay} /> : <DaySentence day={exampleDay} />}
          </section>

          <div className={styles.reasons}>
            {(['once', 'gaps', 'live'] as const).map(reason => (
              <section key={reason}>
                <h2>{t(`landing.${reason}Title`)}</h2>
                <p>{t(`landing.${reason}`)}</p>
              </section>
            ))}
          </div>
        </main>

        <footer className={styles.footer}>
          <p>
            {t('landing.builtWith')} <a href={repositoryUrl}>{t('landing.code')}</a>. {t('common.disclaimer')}
          </p>
        </footer>
      </div>
    </div>
  )
}
