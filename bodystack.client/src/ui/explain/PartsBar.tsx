import styles from './explain.module.css'

export type PartColor = 'eaten' | 'resting' | 'movement' | 'workout' | 'open' | 'dashed'

export interface Part {
  name: string
  value: string
  size: number
  color: PartColor
}

/** Parts next to each other, as long as they are large. The list under it says the same in words. */
export function PartsBar({ parts, isWhole = false }: { parts: Part[][]; isWhole?: boolean }) {
  return (
    <div className={styles.bar} data-whole={isWhole} aria-hidden="true">
      {parts.map((group, index) => (
        <div key={index} style={{ flexGrow: group.reduce((sum, part) => sum + part.size, 0) }}>
          {group.map((part, position) => (
            <i key={position} className={styles[part.color]} style={{ flexGrow: part.size }} />
          ))}
        </div>
      ))}
    </div>
  )
}

export function PartsList({ parts }: { parts: Part[] }) {
  return (
    <dl className={styles.parts}>
      {parts.map((part, index) => (
        <div key={index}>
          <i className={styles[part.color]} aria-hidden="true" />
          <dt>{part.name}</dt>
          <dd>{part.value}</dd>
        </div>
      ))}
    </dl>
  )
}
