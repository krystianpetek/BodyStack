import type { Connection, DayView } from '../../api/contract'
import { NumberLink } from '../explain/NumberLink'
import { clockTime } from '../shared/dates'
import { Facts, type Fact } from '../shared/Facts'
import { useTexts } from '../texts'
import { BlockDetails } from './BlockDetails'
import type { Block } from './dayBlocks'
import styles from './DaySummary.module.css'
import { EatenSourceNote, WatchStandIn } from './FromIntervals'
import { MissingLinks } from './MissingLinks'
import { nutrientFacts } from './nutrientFacts'
import { mayGetSleep, openSides } from './openSides'

interface Props {
  day: DayView
  connections?: Connection[]
  selected: Block | undefined
  detailsId: string
}

/** The balance in words, details of the selected block, nutrients and sleep. */
export function DaySummary({ day, connections, selected, detailsId }: Props) {
  const { t, format } = useTexts()
  const { eaten, sleep } = day

  const facts: Fact[] = []
  if (eaten) {
    facts.push(...nutrientFacts(eaten, ['protein', 'carbohydrate', 'fat'], t, format))
  }
  if (sleep) {
    facts.push([t('details.sleep'), <NumberLink name="sleep">{format.duration(sleep.seconds)}</NumberLink>])
  } else if (day.burned && !mayGetSleep(day) && !day.standIn?.night?.seconds) facts.push([t('details.sleep'), t('details.noData')])

  return (
    <div>
      <DayResult day={day} />
      <EatenSourceNote eaten={eaten} />
      <MissingLinks day={day} connections={connections} />
      <div id={detailsId} aria-live="polite">
        {selected ? <BlockDetails day={day} block={selected} /> : null}
      </div>
      {facts.length > 0 ? (
        <div className={styles.section}>
          <Facts facts={facts} />
        </div>
      ) : null}
      <WatchStandIn day={day} />
    </div>
  )
}

function DayResult({ day }: { day: DayView }) {
  const { t, format } = useTexts()

  if (day.state === 'complete') {
    const balance = day.balance ?? 0
    const amount = format.kcal(Math.abs(balance))
    const result = balance < 0 ? 'deficit' : balance > 0 ? 'surplus' : 'even'
    return (
      <p className={styles.result}>
        <NumberLink name="balance">{t(`day.${result}`, { amount })}</NumberLink>
      </p>
    )
  }

  const asOf = day.asOf && t('day.asOf', { time: clockTime(day.asOf) })
  const open = openSides(day)
  const isWaiting = open.some(({ reason }) => reason === 'waiting')
  const [title, help] = {
    current: [t('day.current'), asOf && day.burned ? `${asOf} ${t('day.restingSoFar')}` : asOf],
    future: [t('day.future'), t('day.futureHelp')],
    incomplete:
      open.length > 0 && day.missing.length === 0
        ? [t(isWaiting ? 'day.noBalanceYet' : 'day.noBalance'), t(`day.open.${isWaiting ? 'waiting' : open[0].reason}`)]
        : [t('day.noBalance'), t(`day.${missingKey(day)}`)],
  }[day.state]

  return (
    <>
      <p className={styles.result}>{title}</p>
      {help ? <p>{help}</p> : null}
    </>
  )
}

function missingKey({ missing }: DayView) {
  if (missing.length > 1) return 'missingBoth'
  return missing[0] === 'meals' ? 'missingMeals' : 'missingWatch'
}
