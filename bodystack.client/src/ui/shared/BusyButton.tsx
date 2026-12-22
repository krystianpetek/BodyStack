import type { ReactNode } from 'react'
import styles from './shared.module.css'

interface Props {
  isBusy: boolean
  busyText: string
  children: ReactNode
  variant?: 'primary' | 'secondary'
  /** Leave out inside a form, where the button submits it. */
  onClick?: () => void
}

/** Stays focusable while busy, so keyboard and screen reader users do not lose their place. */
export function BusyButton({ isBusy, busyText, children, variant = 'primary', onClick }: Props) {
  return (
    <button
      type={onClick ? 'button' : 'submit'}
      className={styles[variant]}
      aria-disabled={isBusy}
      onClick={event => {
        if (isBusy) event.preventDefault()
        else onClick?.()
      }}
    >
      {isBusy ? busyText : children}
    </button>
  )
}
