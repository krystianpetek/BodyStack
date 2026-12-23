import type { ReactNode } from 'react'
import sentenceStyles from '../shared/SentenceView.module.css'
import type { CheckSentence } from '../sentences/checkSentence'
import styles from './check.module.css'

interface Props {
  sentence: CheckSentence
  children?: ReactNode
}

/** The answer in large letters and what is needed to read it well. Read out when it changes. */
export function Answer({ sentence, children }: Props) {
  const [before, after] = sentence.template.split('{result}')

  return (
    <div className={sentenceStyles.wrapper} role="status">
      <p className={sentenceStyles.sentence}>
        {before}
        {sentence.result ? (
          <span className={styles.together}>
            <mark className={styles.result}>{sentence.result}</mark>
            {/^\S*/.exec(after ?? '')?.[0]}
          </span>
        ) : null}
        {sentence.result ? (after ?? '').replace(/^\S*/, '') : null}
      </p>
      <p className={styles.help}>
        {sentence.help} {children}
      </p>
    </div>
  )
}
