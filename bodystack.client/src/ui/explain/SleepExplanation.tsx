import type { DayView, Sleep, SleepPartKind } from '../../api/contract'
import { clockTime } from '../shared/dates'
import { Facts, type Fact } from '../shared/Facts'
import { useTexts } from '../texts'
import { PartsBar, PartsList, type Part, type PartColor } from './PartsBar'
import { StepByStep, type Step } from './StepByStep'
import { sum } from './sum'
import { Words } from './Words'

const colors: Record<SleepPartKind, PartColor> = {
  deep: 'resting',
  light: 'workout',
  rem: 'movement',
  awake: 'dashed',
  unknown: 'workout',
  nap: 'open',
}

/** Stages make up the night, and naps come on top. */
export function SleepExplanation({ sleep, recentNights }: { sleep: Sleep; recentNights: DayView['recentNights'] }) {
  const { t, format } = useTexts()
  const naps = sleep.sessions.filter(session => session.isNap)
  const parts = sleep.parts.map(({ kind, minutes }) => ({
    kind,
    name: t(`explain.sleep.parts.${kind}`),
    value: format.duration(minutes * 60),
    size: minutes,
    color: colors[kind],
  }))
  const nightParts = parts.filter(({ kind }) => kind !== 'nap')
  const hasStages = nightParts.some(({ kind }) => kind === 'deep' || kind === 'light' || kind === 'rem')

  const night: Step = {
    name: t('explain.sleep.night'),
    title: <Words text="explain.sleep.nightTitle" amount={format.duration(sleep.nightSeconds)} />,
    help: [
      t(hasStages ? 'explain.sleep.stages' : 'explain.sleep.noStages'),
      nightParts.some(({ kind }) => kind === 'awake') && t('explain.sleep.awakeIncluded'),
      sleep.awakeOutsideMinutes !== null &&
        t('explain.sleep.awakeOutside', { amount: format.duration(sleep.awakeOutsideMinutes * 60) }),
    ],
    list: <PartsList parts={nightParts} />,
  }

  const nap: Step = {
    name: t('explain.sleep.nap'),
    title: (
      <Words
        text={naps.length > 1 ? 'explain.sleep.napsTitle' : 'explain.sleep.napTitle'}
        amount={format.duration(sleep.napSeconds)}
      />
    ),
    help: [t('explain.sleep.napHelp')],
    list: <PartsList parts={parts} />,
  }

  const facts: Fact[] = sleep.sessions.map(session => [
    t(session.isNap ? 'explain.sleep.napFromTo' : 'explain.sleep.nightFromTo'),
    `${clockTime(session.start)}–${clockTime(session.end)}`,
  ])
  if (sleep.avgHrv !== null) {
    facts.push([t('explain.sleep.hrv'), t('explain.sleep.milliseconds', { value: format.number(sleep.avgHrv) })])
  }
  if (sleep.lowestHeartRate !== null) {
    facts.push([t('explain.sleep.lowestHeartRate'), t('details.beats', { value: format.number(sleep.lowestHeartRate) })])
  }

  const result: Step = {
    name: t('explain.result'),
    title: <Words text="explain.sleep.resultTitle" amount={format.duration(sleep.seconds)} />,
    help: [sum(parts.map(({ value }) => value), format.duration(sleep.minutes * 60)), t('explain.sleep.wakingDay')],
    list: (
      <>
        <Facts facts={facts} />
        <h3>{t('explain.sleep.recentNights')}</h3>
        <Facts
          facts={recentNights.map((night): Fact => [
            t('details.nightBefore', { date: format.dayAndMonth(night.date) }),
            night.seconds === null ? t('details.noData') : format.duration(night.seconds),
          ])}
        />
      </>
    ),
  }

  const steps = [...(sleep.nightSeconds > 0 ? [night] : []), ...(naps.length > 0 ? [nap] : []), result]

  return (
    <StepByStep
      number="sleep"
      steps={steps}
      picture={step => {
        const shown: Part[] = steps[step] === night ? nightParts : parts
        return <PartsBar parts={[shown]} />
      }}
    />
  )
}
