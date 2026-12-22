import { Trans } from 'react-i18next'
import type { ParseKeys } from 'i18next'
import { useTexts } from '../texts'
import styles from './explain.module.css'

/** A sentence from the texts, with its amount in the colour of what it counts. */
export function Words({ text, amount }: { text: ParseKeys; amount?: string }) {
  const { t } = useTexts()

  return (
    <Trans
      t={t}
      i18nKey={text}
      values={{ amount }}
      components={{
        eaten: <strong className={styles.eaten} />,
        burned: <strong className={styles.burned} />,
        workout: <strong className={styles.workout} />,
      }}
    />
  )
}
