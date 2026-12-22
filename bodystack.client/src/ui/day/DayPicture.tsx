import { useId, useState } from 'react'
import type { Connection, DayView } from '../../api/contract'
import { dayBlocks } from './dayBlocks'
import styles from './DayPicture.module.css'
import { DayStacks } from './DayStacks'
import { DaySummary } from './DaySummary'

/** The day as two stacks, with a summary beside them. */
export function DayPicture({ day, connections }: { day: DayView; connections?: Connection[] }) {
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const detailsId = useId()
  const selected = dayBlocks(day.eaten, day.burned).find(block => block.id === selectedId)

  return (
    <div className={styles.wrapper}>
      <div className={styles.columns}>
        <DayStacks
          day={day}
          connections={connections}
          selectedId={selectedId}
          onSelect={id => setSelectedId(id === selectedId ? null : id)}
          detailsId={detailsId}
        />
        <DaySummary day={day} connections={connections} selected={selected} detailsId={detailsId} />
      </div>
    </div>
  )
}
