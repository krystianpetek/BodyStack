import { useContext, type ReactNode } from 'react'
import type { Burned, Connection, DayView, Eaten } from '../../api/contract'
import { daySentence } from '../sentences/daySentence'
import { CanExplain } from '../explain/CanExplain'
import { NumberLink } from '../explain/NumberLink'
import type { NumberName } from '../explain/numbers'
import { Facts, type Fact } from '../shared/Facts'
import { SentenceView } from '../shared/SentenceView'
import { useTexts } from '../texts'
import { burnedBlocks } from './dayBlocks'
import styles from './DaySentence.module.css'
import { EatenSourceNote, WatchStandIn } from './FromIntervals'
import { MissingLinks } from './MissingLinks'
import { knownNights } from './openSides'
import { nightText } from './nightText'
import { nutrientFacts, nutrients } from './nutrientFacts'
import { useDayNames } from './useDayNames'

export function DaySentence({ day, connections }: { day: DayView; connections?: Connection[] }) {
  const { t, language } = useTexts()

  return (
    <>
      <SentenceView
        sentence={daySentence(day, language, connections)}
        details={{
          eaten: day.eaten ? (
            <Explained name="eaten">
              <EatenDetails eaten={day.eaten} />
            </Explained>
          ) : null,
          burned: day.burned ? (
            <Explained name="burned">
              <BurnedDetails burned={day.burned} />
            </Explained>
          ) : null,
          sleep: day.sleep ? (
            <Explained name="sleep">
              <SleepDetails day={day} />
            </Explained>
          ) : (
            <SleepDetails day={day} />
          ),
        }}
      />
      {day.balance !== null ? (
        <p className={styles.balance}>
          <NumberLink name="balance" isAmount={false}>{t('explain.whereFrom.balance')}</NumberLink>
        </p>
      ) : null}
      <EatenSourceNote eaten={day.eaten} />
      <MissingLinks day={day} connections={connections} />
      <WatchStandIn day={day} />
    </>
  )
}

/** Details that end with a way to the full explanation. */
function Explained({ name, children }: { name: NumberName; children: ReactNode }) {
  const { t } = useTexts()
  if (!useContext(CanExplain)) return children

  return (
    <>
      {children}
      <p className={styles.explained}>
        <NumberLink name={name} isAmount={false}>{t(`explain.whereFrom.${name}`)}</NumberLink>
      </p>
    </>
  )
}

function EatenDetails({ eaten }: { eaten: Eaten }) {
  const { t, format } = useTexts()
  const { mealName } = useDayNames()

  return (
    <Facts
      facts={[
        ...eaten.meals.map((meal): Fact => [mealName(meal), format.kcal(meal.kcal)]),
        ...nutrientFacts(eaten, nutrients, t, format),
      ]}
    />
  )
}

function BurnedDetails({ burned }: { burned: Burned }) {
  const { t, format } = useTexts()
  const { blockName } = useDayNames()

  return (
    <Facts
      facts={burnedBlocks(burned)
        .reverse()
        .map(({ kcal, source }) => [
          blockName(source),
          source.kind === 'workout' && kcal === 0 ? t('day.noKcal') : format.kcal(kcal),
        ])}
    />
  )
}

function SleepDetails({ day }: { day: DayView }) {
  const { t, format } = useTexts()
  const { sleep } = day

  return (
    <Facts
      facts={[
        ...(sleep && sleep.napSeconds > 0
          ? ([
              [t('details.night'), format.duration(sleep.nightSeconds)],
              [t('details.naps'), format.duration(sleep.napSeconds)],
            ] satisfies Fact[])
          : []),
        ...knownNights(day).map((night): Fact => [
          t('details.nightBefore', { date: format.dayAndMonth(night.date) }),
          nightText(night, t, format),
        ]),
      ]}
    />
  )
}
