import type { NightCheck } from '../../api/contract'
import { parseDate } from '../shared/dates'
import { effectValue } from '../sentences/checkSentence'
import { useTexts } from '../texts'
import styles from './check.module.css'
import { scaleOf } from './scale'

const stripHeight = 60

/** One dot per night, in two strips on one axis. The same nights are in the table below it. */
export function NightsChart({ check }: { check: NightCheck }) {
  const { t, format, language } = useTexts()
  const inMinutes = check.effect === 'deepSleep' || check.effect === 'sleepLength'
  const scale = scaleOf(
    check.nights.map(night => night.value),
    { inMinutes, maxTicks: inMinutes ? 5 : 8 },
  )
  const value = (amount: number) => effectValue(check.effect, amount, format, language)
  const groups = [
    { name: t(`check.groups.${check.cause}`), after: true, ...check.after },
    { name: t('check.otherNights'), after: false, ...check.others },
  ]

  const description = [
    t('check.chart'),
    ...groups.map(({ name, nights, average }) =>
      average === null
        ? `${t('check.count', { name, nights })}.`
        : t('check.chartGroup', { name, nights: format.number(nights), value: value(average) }),
    ),
  ].join(' ')

  return (
    <div className={styles.nights} role="img" aria-label={description}>
      {groups.map(({ name, after, nights, average }) => (
        <div key={name} className={styles.group}>
          <p className={styles.groupName}>
            <span className={after ? styles.keyAfter : styles.keyOther} />
            {t('check.count', { name, nights: format.number(nights) })}
          </p>
          <div className={styles.strip}>
            <svg width="100%" height={stripHeight} className={after ? styles.dotsAfter : styles.dotsOther}>
              {check.nights
                .filter(night => night.after === after)
                .map(night => (
                  <circle key={night.date} cx={`${scale.at(night.value) * 100}%`} cy={heightOf(night.date)} r="4">
                    <title>{`${format.fullDate(night.date)}: ${value(night.value)}`}</title>
                  </circle>
                ))}
            </svg>
            {average === null ? null : (
              <div className={styles.average} style={{ left: `${scale.at(average) * 100}%` }}>
                <span className={scale.at(average) > 0.5 ? styles.onTheLeft : undefined}>
                  {t('check.average', { value: value(average) })}
                </span>
              </div>
            )}
          </div>
        </div>
      ))}
      <div className={styles.axis}>
        {scale.ticks.map(tick => (
          <span key={tick} style={{ left: `${scale.at(tick) * 100}%` }}>
            {inMinutes ? format.duration(tick * 60) : format.number(tick, 1)}
          </span>
        ))}
      </div>
    </div>
  )
}

/** Spreads the dots over the strip, so that they cover each other less. Always the same for the same night. */
function heightOf(date: string): number {
  const day = parseDate(date).getTime() / 86_400_000
  const share = Math.abs(Math.sin(day * 12.9898) * 43758.5453) % 1
  return 6 + share * (stripHeight - 12)
}
