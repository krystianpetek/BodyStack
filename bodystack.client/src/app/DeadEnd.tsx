import { Link } from 'react-router-dom'
import styles from '../ui/account/account.module.css'
import shared from '../ui/shared/shared.module.css'
import { usePageTitle } from './usePageTitle'

interface Props {
  title: string
  help: string
  to: string
  /** The text of the link that leads back. */
  children: string
}

/** A page with nothing to show, and a way back. */
export function DeadEnd({ title, help, to, children }: Props) {
  usePageTitle(title)

  return (
    <>
      <h1 className={styles.title}>{title}</h1>
      <p className={styles.help}>{help}</p>
      <Link className={shared.primary} to={to}>
        {children}
      </Link>
    </>
  )
}
