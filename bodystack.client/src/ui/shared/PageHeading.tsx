import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import styles from './shared.module.css'

interface Props {
  title: string
  previous: Step
  next: Step
  /** Usually the view switch. */
  children?: ReactNode
}

export interface Step {
  label: string
  /** Null when there is nowhere further to go. */
  to: string | null
}

export function PageHeading({ title, previous, next, children }: Props) {
  return (
    <div className={styles.pageHeading}>
      <StepLink {...previous} path="M10 3 5 8l5 5" />
      <StepLink {...next} path="m6 3 5 5-5 5" />
      <h1>{title}</h1>
      {children}
    </div>
  )
}

function StepLink({ label, to, path }: Step & { path: string }) {
  const icon = (
    <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
      <path d={path} fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  )

  return to ? (
    <Link className={styles.step} to={to} aria-label={label}>
      {icon}
    </Link>
  ) : (
    <span className={styles.step} role="link" aria-disabled="true" aria-label={label}>
      {icon}
    </span>
  )
}
