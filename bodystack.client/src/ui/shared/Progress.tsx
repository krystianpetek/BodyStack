import { useId, type ReactNode } from 'react'
import styles from './Progress.module.css'

interface Props {
  done: number
  /** 0 while the amount of work is not known yet. */
  total: number
  /** Says the same in words. */
  children: ReactNode
}

export function Progress({ done, total, children }: Props) {
  const id = useId()

  return (
    <div className={styles.progress}>
      <p id={id}>{children}</p>
      <progress aria-labelledby={id} max={total || undefined} value={total === 0 ? undefined : done} />
    </div>
  )
}
