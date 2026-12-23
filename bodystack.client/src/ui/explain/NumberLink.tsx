import { useContext, useId, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { useTexts } from '../texts'
import { CanExplain } from './CanExplain'
import styles from './explain.module.css'
import { searchFor, type NumberName } from './numbers'

interface Props {
  name: NumberName
  /** An amount does not say where it leads, so a screen reader hears that too. */
  isAmount?: boolean
  children: ReactNode
}

/** A number of the day that opens its own explanation. */
export function NumberLink({ name, isAmount = true, children }: Props) {
  const { t } = useTexts()
  const canExplain = useContext(CanExplain)
  const hintId = useId()

  if (!canExplain) return isAmount ? children : null

  return (
    <>
      <Link
        className={styles.number}
        to={{ search: searchFor(name) }}
        data-number={name}
        aria-describedby={isAmount ? hintId : undefined}
      >
        {children}
      </Link>
      {isAmount ? (
        <span id={hintId} hidden>
          {t('explain.open')}
        </span>
      ) : null}
    </>
  )
}
