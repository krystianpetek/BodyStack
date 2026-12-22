import { memo, useRef, type CSSProperties, type KeyboardEvent } from 'react'
import { Link } from 'react-router-dom'
import type { YearDay, YearView } from '../../api/year'
import { paths } from '../../app/paths'
import { plainHighlighted } from '../sentences/highlight'
import { yearDaySentence } from '../sentences/yearSentence'
import { useTexts } from '../texts'
import styles from './YearWall.module.css'
import { highestStack, isLongRun, isNumbered, matches, yearMonths, type YearFilter } from './yearDays'

interface Props {
  view: YearView
  filter: YearFilter
  /** The day being read. */
  selected: string | null
  onSelect: (date: string) => void
}

/**
 * Every day as two small stacks that open the day. Only one of them is in the tab order, and the arrow keys move
 * between the highlighted ones, so nobody has to press Tab 365 times.
 */
export function YearWall({ view, filter, selected, onSelect }: Props) {
  const { t, format } = useTexts()
  const wall = useRef<HTMLDivElement>(null)
  const highest = highestStack(view.days)
  const shown = view.days.filter(day => matches(day, filter))
  const entry = shown.find(day => day.date === selected) ?? shown.at(-1)

  const move = (event: KeyboardEvent<HTMLDivElement>) => {
    const from = event.target instanceof HTMLElement ? event.target.closest<HTMLElement>('[data-date]') : null
    if (!from || !wall.current || event.altKey || event.ctrlKey || event.metaKey) return
    const days = [...wall.current.querySelectorAll<HTMLElement>('[data-date][data-shown]')]
    const next = nextDay(event.key, from, days)
    if (next === undefined) return
    event.preventDefault()
    next?.focus()
  }

  return (
    <div className={styles.wrapper}>
      <div
        ref={wall}
        className={styles.wall}
        role="group"
        aria-label={t('year.picture', { from: format.fullDate(view.from), to: format.fullDate(view.to) })}
        onKeyDown={move}
      >
        <div className={styles.numbers} aria-hidden="true">
          {Array.from({ length: 31 }, (_, index) => (
            <span key={index}>{isNumbered(index + 1) ? index + 1 : null}</span>
          ))}
        </div>
        {yearMonths(view).map(({ month, days }, index) => (
          <div
            key={month}
            className={days.some(day => day) ? styles.month : `${styles.month} ${styles.blank}`}
            role="group" aria-label={format.month(month)}>
            <span className={styles.name} aria-hidden="true">
              {format.shortMonth(month)}
              {index === 0 || month.endsWith('-01') ? <span className={styles.year}>{month.slice(0, 4)}</span> : null}
            </span>
            <div className={styles.days}>
              {days.map((day, position) =>
                day ? (
                  <Day
                    key={day.date}
                    day={day}
                    highest={highest}
                    isShown={matches(day, filter)}
                    isSelected={day.date === selected}
                    isEntry={day === entry}
                    onSelect={onSelect}
                  />
                ) : (
                  <span key={position} />
                ),
              )}
            </div>
          </div>
        ))}
      </div>
    </div>
  )
}

interface DayProps {
  day: YearDay
  highest: number
  isShown: boolean
  isSelected: boolean
  isEntry: boolean
  onSelect: (date: string) => void
}

/** Pointing at a day changes only that one and the one before, not all 365. */
const Day = memo(function Day({ day, highest, isShown, isSelected, isEntry, onSelect }: DayProps) {
  const { language } = useTexts()
  // A finger cannot point without touching, so the first touch reads the day and the second one opens it.
  const isFirstTouch = useRef(false)

  return (
    <Link
      to={paths.day(day.date)}
      className={`${styles.day} ${isSelected ? styles.selected : ''}`}
      data-date={day.date}
      data-shown={isShown || undefined}
      tabIndex={isEntry ? 0 : -1}
      aria-label={plainHighlighted(yearDaySentence(day, language))}
      onPointerDown={event => {
        isFirstTouch.current = event.pointerType === 'touch' && !isSelected
      }}
      onPointerEnter={event => {
        if (event.pointerType !== 'touch') onSelect(day.date)
      }}
      onFocus={() => onSelect(day.date)}
      onClick={event => {
        if (isFirstTouch.current) event.preventDefault()
        isFirstTouch.current = false
        onSelect(day.date)
      }}
    >
      <Stack kcal={day.eaten} highest={highest} color={styles.eaten} />
      <Stack kcal={day.burned} highest={highest} color={isLongRun(day) ? styles.longRun : styles.burned} />
    </Link>
  )
})

function Stack({ kcal, highest, color }: { kcal: number | null; highest: number; color: string }) {
  return kcal === null ? (
    <span className={styles.gap} />
  ) : (
    <span className={color} style={{ '--size': kcal / highest } as CSSProperties} />
  )
}

/** Null when there is nothing in that direction, undefined for keys that do not move. */
function nextDay(key: string, from: HTMLElement, days: HTMLElement[]): HTMLElement | null | undefined {
  const date = from.dataset.date!
  switch (key) {
    case 'ArrowLeft':
      return days.filter(day => day.dataset.date! < date).at(-1) ?? null
    case 'ArrowRight':
      return days.find(day => day.dataset.date! > date) ?? null
    case 'Home':
      return days[0] ?? null
    case 'End':
      return days.at(-1) ?? null
    case 'ArrowUp':
    case 'ArrowDown':
      return nearestInNextLine(from, days, key === 'ArrowUp' ? -1 : 1)
    default:
      return undefined
  }
}

/** Goes by what is on screen, because a month takes one line or several, depending on the width. */
function nearestInNextLine(from: HTMLElement, days: HTMLElement[], direction: 1 | -1): HTMLElement | null {
  const start = from.getBoundingClientRect()
  let best: { day: HTMLElement; down: number; aside: number } | null = null
  for (const day of days) {
    const place = day.getBoundingClientRect()
    const down = (place.top - start.top) * direction
    const aside = Math.abs(place.left - start.left)
    if (down < 1) continue
    if (!best || down < best.down - 1 || (down < best.down + 1 && aside < best.aside)) best = { day, down, aside }
  }
  return best?.day ?? null
}
