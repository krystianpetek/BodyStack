import { useEffect, useId, useState, type CSSProperties, type ReactNode } from 'react'
import type { Connection, DayView, MissingSide, Service } from '../../api/contract'
import { NumberLink } from '../explain/NumberLink'
import type { NumberName } from '../explain/numbers'
import { wordings } from '../sentences/sentence'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import { burnedBlocks, eatenBlocks, type Block } from './dayBlocks'
import styles from './DayStacks.module.css'
import { missingReason, serviceOf } from './missingReason'
import { openReason, waitsForIntervals } from './openSides'
import { blockHeight, fitsLabel, labelLines, stackScale, type StackScale } from './stackScale'
import { useDayNames } from './useDayNames'

interface Props {
  day: DayView
  connections?: Connection[]
  selectedId: string | null
  onSelect: (id: string) => void
  /** Id of the element that shows the details of the selected block. */
  detailsId: string
}

/** Eaten and burned side by side on one scale, so equal heights always mean equal energy. */
export function DayStacks({ day, connections, selectedId, onSelect, detailsId }: Props) {
  const { t, language, format } = useTexts()
  const { eaten, burned, balance } = day
  const scale = stackScale(eaten?.kcal ?? 0, burned?.kcal ?? 0)
  const selection = { selectedId, onSelect, detailsId }

  const missingText = (side: MissingSide) => {
    const reason = missingReason(side, connections)
    return t(`missing.${side}.${reason === 'connected' && day.state === 'future' ? 'future' : reason}`)
  }

  const absent = (side: MissingSide, unit: string) => {
    const reason = openReason(day, side)
    if (reason === 'waiting') return <WaitingStack side={side} service={side === 'meals' && waitsForIntervals(day) ? 'intervals' : serviceOf[side]} />
    return reason === 'failed' ? (
      <MissingStack value="?" unit={t(`day.waiting.${side}`)}>
        {t(`updates.failed.${side}`)}
      </MissingStack>
    ) : (
      <MissingStack unit={unit}>{missingText(side)}</MissingStack>
    )
  }

  return (
    <div>
      <div className={styles.stacks}>
        {eaten ? (
          <Stack
            name="eaten"
            total={format.number(eaten.kcal)}
            unit={wordings[language].eaten(eaten.kcal)}
            blocks={eatenBlocks(eaten)}
            shortBy={balance !== null && balance < 0 ? -balance : 0}
            scale={scale}
            {...selection}
          />
        ) : (
          absent('meals', t('day.noMeals'))
        )}
        {burned ? (
          <Stack
            name="burned"
            total={format.number(burned.kcal)}
            unit={wordings[language].burned(burned.kcal)}
            blocks={burnedBlocks(burned)}
            shortBy={balance !== null && balance > 0 ? balance : 0}
            scale={scale}
            {...selection}
          />
        ) : (
          absent('watch', t('day.noWatch'))
        )}
      </div>
      {scale.shrunkBy > 0 ? (
        <p className={styles.note}>{t('day.shrunk', { percent: format.percent(scale.shrunkBy) })}</p>
      ) : null}
    </div>
  )
}

interface StackProps {
  name: NumberName
  total: string
  unit: string
  blocks: Block[]
  /** How much lower this stack is than the other one, in kcal. */
  shortBy: number
  scale: StackScale
  selectedId: string | null
  onSelect: (id: string) => void
  detailsId: string
}

function Stack({ name, total, unit, blocks, shortBy, scale, selectedId, onSelect, detailsId }: StackProps) {
  const { t, format } = useTexts()
  const { blockName } = useDayNames()
  const headingId = useId()
  const smallBlocks = blocks.filter(block => !fitsLabel(block.kcal, scale))
  const amount = (kcal: number) => (kcal > 0 ? format.number(kcal) : t('day.noKcal'))

  return (
    <section className={styles.stack} aria-labelledby={headingId}>
      <div className={styles.column}>
        <Total id={headingId} value={total} unit={unit} number={name} />
        {shortBy > 0 ? (
          <div className={styles.difference} style={{ height: blockHeight(shortBy, scale) }}>
            {fitsLabel(shortBy, scale) ? t('day.less', { amount: format.number(shortBy) }) : null}
          </div>
        ) : null}
        {blocks.map(block => {
          const height = blockHeight(block.kcal, scale)
          const color = styles[block.source.kind]
          const style = {
            height,
            '--gap': `${Math.min(3, height / 3)}px`,
            '--lines': labelLines(block.kcal, scale),
          } as CSSProperties

          // The labelled button below the stack does the same, so this one is for the mouse only.
          return smallBlocks.includes(block) ? (
            <button
              key={block.id}
              type="button"
              tabIndex={-1}
              aria-hidden="true"
              data-selected={selectedId === block.id}
              className={`${styles.block} ${styles.unlabelled} ${color}`}
              style={style}
              onClick={() => onSelect(block.id)}
            />
          ) : (
            <button
              key={block.id}
              type="button"
              className={`${styles.block} ${color}`}
              style={style}
              aria-expanded={selectedId === block.id}
              aria-controls={detailsId}
              onClick={() => onSelect(block.id)}
            >
              <span className={styles.name}>{blockName(block.source)}</span>{' '}
              <span className={styles.amount}>
                {format.number(block.kcal)} <span className={shared.visuallyHidden}>kcal</span>
              </span>
            </button>
          )
        })}
      </div>
      {smallBlocks.length > 0 ? (
        <ul className={styles.small} aria-label={t('day.smallBlocks')}>
          {smallBlocks.map(block => (
            <li key={block.id}>
              <button
                type="button"
                aria-expanded={selectedId === block.id}
                aria-controls={detailsId}
                onClick={() => onSelect(block.id)}
              >
                <span className={`${styles.swatch} ${styles[block.source.kind]}`} aria-hidden="true" />
                <span className={styles.smallName}>{blockName(block.source)}</span>{' '}
                <span className={styles.amount}>
                  {amount(block.kcal)}{' '}
                  {block.kcal > 0 ? <span className={shared.visuallyHidden}>kcal</span> : null}
                </span>
              </button>
            </li>
          ))}
        </ul>
      ) : null}
    </section>
  )
}

/** Say so when a service takes longer than people expect. */
const slowAfterMilliseconds = 20_000

/** Looks like loading. The stack takes this place as soon as it comes, whatever the other one does. */
function WaitingStack({ side, service }: { side: MissingSide; service: Service }) {
  const { t } = useTexts()
  const [isSlow, setIsSlow] = useState(false)
  const headingId = useId()

  useEffect(() => {
    const timer = setTimeout(() => setIsSlow(true), slowAfterMilliseconds)
    return () => clearTimeout(timer)
  }, [])

  return (
    <section className={styles.stack} aria-labelledby={headingId} aria-busy="true">
      <div className={styles.column}>
        <Total id={headingId} value="…" unit={t(`day.waiting.${side}`)} />
        <p className={`${styles.waiting} ${styles[side]}`}>{t(`day.${isSlow ? 'slow' : 'fetching'}.${service}`)}</p>
      </div>
    </section>
  )
}

function MissingStack({ value, unit, children }: { value?: string; unit: string; children: ReactNode }) {
  const { t } = useTexts()
  const headingId = useId()

  return (
    <section className={styles.stack} aria-labelledby={headingId}>
      <div className={styles.column}>
        <Total id={headingId} value={value ?? t('day.none')} unit={unit} />
        <p className={styles.missing}>{children}</p>
      </div>
    </section>
  )
}

interface TotalProps {
  id: string
  value: string
  unit: string
  /** The number to explain. Left out when there is no number. */
  number?: NumberName
}

function Total({ id, value, unit, number }: TotalProps) {
  return (
    <h2 id={id} className={styles.total}>
      {number ? (
        <NumberLink name={number}>
          {value}
          <span className={shared.visuallyHidden}> kcal</span>
        </NumberLink>
      ) : (
        value
      )}{' '}
      <small>{unit}</small>
    </h2>
  )
}
