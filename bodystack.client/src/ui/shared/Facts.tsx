import { Fragment, type ReactNode } from 'react'
import styles from './shared.module.css'

export type Fact = [name: string, value: ReactNode]

/** A list of names and values, such as "Protein, 148 g". */
export function Facts({ facts }: { facts: Fact[] }) {
  return (
    <dl className={styles.facts}>
      {facts.map(([name, value], index) => (
        <Fragment key={index}>
          <dt>{name}</dt>
          <dd>{value}</dd>
        </Fragment>
      ))}
    </dl>
  )
}
