import type { Highlighted } from '../sentences/highlight'
import styles from './HighlightedText.module.css'

export function HighlightedText({ parts }: { parts: Highlighted }) {
  return parts.map((part, index) =>
    typeof part === 'string' ? (
      part
    ) : (
      <span key={index} className={`${styles.phrase} ${styles[part.tone]}`}>
        {part.text}
      </span>
    ),
  )
}
