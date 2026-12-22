import { useTexts } from '../texts'
import styles from './shared.module.css'
import type { View } from './useStoredView'

interface Props {
  view: View
  onChange: (view: View) => void
  /** What the picture is called on this screen. */
  pictureLabel: string
}

export function ViewSwitch({ view, onChange, pictureLabel }: Props) {
  const { t } = useTexts()

  return (
    <div className={styles.switch} role="group" aria-label={t('view.label')}>
      <button type="button" aria-pressed={view === 'picture'} onClick={() => onChange('picture')}>
        {pictureLabel}
      </button>
      <button type="button" aria-pressed={view === 'sentence'} onClick={() => onChange('sentence')}>
        {t('view.sentence')}
      </button>
    </div>
  )
}
