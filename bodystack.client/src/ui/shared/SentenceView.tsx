import { useId, useState, type ReactNode } from 'react'
import { splitSentence, type PhraseKey, type Sentence } from '../sentences/sentence'
import styles from './SentenceView.module.css'

interface Props {
  sentence: Sentence
  /** What opens under the sentence when a phrase is clicked. */
  details: Partial<Record<PhraseKey, ReactNode>>
}

export function SentenceView({ sentence, details }: Props) {
  const [open, setOpen] = useState<PhraseKey | null>(null)
  const detailsId = useId()

  return (
    <div className={styles.wrapper}>
      <p className={styles.sentence}>
        {splitSentence(sentence).map((part, index) =>
          part.kind === 'text' ? (
            part.text
          ) : (
            <span key={index} className={styles.together}>
              <button
                type="button"
                className={`${styles.phrase} ${styles[part.key]}`}
                aria-expanded={open === part.key}
                data-number={part.key}
                aria-controls={detailsId}
                onClick={() => setOpen(open === part.key ? null : part.key)}
              >
                {part.text}
              </button>
              {part.after}
            </span>
          ),
        )}
      </p>
      <div id={detailsId} aria-live="polite">
        {open && details[open] ? <div className={styles.details}>{details[open]}</div> : null}
      </div>
    </div>
  )
}
