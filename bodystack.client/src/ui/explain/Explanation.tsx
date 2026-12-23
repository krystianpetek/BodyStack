import { useEffect, useRef } from 'react'
import { Link, useLocation } from 'react-router-dom'
import type { DayView } from '../../api/contract'
import { knownNights, mayGetSleep, openReason, openSides, type OpenReason } from '../day/openSides'
import { useTexts } from '../texts'
import { BalanceExplanation } from './BalanceExplanation'
import { BurnedExplanation } from './BurnedExplanation'
import { EatenExplanation } from './EatenExplanation'
import styles from './explain.module.css'
import { hasNumber, numberNames, searchFor, type NumberName } from './numbers'
import { SleepExplanation } from './SleepExplanation'

/**
 * Where a number of the day comes from, step by step. Every amount here was worked out by the server together with the
 * number itself. Nothing is added up again on this side.
 */
export function Explanation({ day, number }: { day: DayView; number: NumberName }) {
  const { t } = useTexts()
  const { key } = useLocation()
  const container = useRef<HTMLDivElement>(null)
  // An address opened from outside leaves the focus at the top of the page.
  const wasOpenedHere = useRef(key !== 'default')

  useEffect(() => {
    if (wasOpenedHere.current) container.current?.querySelector('h2')?.focus()
  }, [])

  return (
    <div ref={container} className={styles.explanation}>
      <nav className={styles.numbers} aria-label={t('explain.label')}>
        <Link className={styles.back} to={{ search: '' }}>
          <span aria-hidden="true">‹ </span>
          {t('explain.back')}
        </Link>
        <ul>
          {numberNames
            .filter(name => name === number || hasNumber(day, name))
            .map(name => (
              <li key={name}>
                <Link to={{ search: searchFor(name) }} aria-current={name === number ? 'true' : undefined}>
                  {t(`explain.numbers.${name}`)}
                </Link>
              </li>
            ))}
        </ul>
      </nav>
      {/* The key starts every number from its first step. */}
      <Steps key={number} day={day} number={number} />
    </div>
  )
}

function Steps({ day, number }: { day: DayView; number: NumberName }) {
  const { t } = useTexts()

  if (number === 'eaten' && day.eaten) return <EatenExplanation eaten={day.eaten} />
  if (number === 'burned' && day.burned) return <BurnedExplanation burned={day.burned} date={day.date} />
  if (number === 'sleep' && day.sleep) return <SleepExplanation sleep={day.sleep} recentNights={knownNights(day)} />
  if (number === 'balance' && day.eaten && day.burned && day.balance !== null) {
    return <BalanceExplanation eaten={day.eaten.kcal} burned={day.burned.kcal} balance={day.balance} />
  }
  const reason = openReasonOf(day, number)
  return (
    <div className={styles.words}>
      <h2 tabIndex={-1}>{t(reason ? `explain.unknown.${reason}` : `explain.missing.${number}`)}</h2>
    </div>
  )
}

function openReasonOf(day: DayView, number: NumberName): OpenReason | null {
  switch (number) {
    case 'eaten':
      return openReason(day, 'meals')
    case 'burned':
      return openReason(day, 'watch')
    case 'sleep':
      return mayGetSleep(day) ? (day.updates.checking.includes('watch') ? 'waiting' : 'failed') : null
    case 'balance':
      return day.state === 'incomplete' && day.missing.length === 0 ? (openSides(day)[0]?.reason ?? null) : null
  }
}
