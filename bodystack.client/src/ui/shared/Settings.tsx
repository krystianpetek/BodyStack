import { useTexts } from '../texts'
import styles from './AppShell.module.css'
import { useColorTheme } from './useColorTheme'

const languages = ['pl', 'en'] as const

export function Settings() {
  const { t, language, changeLanguage } = useTexts()
  const { theme, toggleTheme } = useColorTheme()

  return (
    <div className={styles.settings}>
      <div className={styles.languages} role="group" aria-label={t('settings.language')}>
        {languages.map((code, index) => (
          <span key={code}>
            {index > 0 ? <span aria-hidden="true">/ </span> : null}
            <button
              type="button"
              lang={code}
              aria-label={code === 'pl' ? 'PL, polski' : 'EN, English'}
              aria-pressed={language === code}
              onClick={() => void changeLanguage(code)}
            >
              {code === 'pl' ? 'PL' : 'EN'}
            </button>
          </span>
        ))}
      </div>
      <button
        type="button"
        className={styles.theme}
        aria-label={theme === 'dark' ? t('settings.useLight') : t('settings.useDark')}
        onClick={toggleTheme}
      >
        <svg viewBox="0 0 20 20" width="20" height="20" aria-hidden="true">
          <circle cx="10" cy="10" r="7" fill="none" stroke="currentColor" strokeWidth="2" />
          <path d="M10 3a7 7 0 0 1 0 14Z" fill="currentColor" />
        </svg>
      </button>
    </div>
  )
}
