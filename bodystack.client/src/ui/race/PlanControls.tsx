import { useId, useState, type ReactNode } from 'react'
import type { RacePlan, RacePlanView } from '../../api/races'
import { parseNumber } from '../shared/parseNumber'
import shared from '../shared/shared.module.css'
import { TextField } from '../shared/TextField'
import { useTexts } from '../texts'
import styles from './RacePage.module.css'

const timeStep = 300

interface Props {
  view: RacePlanView
  tried: Partial<RacePlan>
  onTry: (changes: Partial<RacePlan>) => void
  /** Saving, or why it is not possible. */
  children: ReactNode
}

export function PlanControls({ view, tried, onTry, children }: Props) {
  const { t, format } = useTexts()
  const { limits, suggested, targetSeconds } = view
  const plan = { ...view.plan, ...tried }
  const [gelGrams, setGelGrams] = useState(String(plan.gelGrams))
  const target = targetSeconds && Math.min(limits.maxSeconds, Math.max(limits.minSeconds, Math.round(targetSeconds / timeStep) * timeStep))
  const suggestedSeconds = suggested && Math.round(suggested.likely / timeStep) * timeStep

  return (
    <div className={styles.controls}>
      <div className={styles.sliders}>
        <Slider
          label={t('race.time')}
          text={format.finishTime(plan.seconds)}
          spokenText={format.duration(plan.seconds)}
          min={limits.minSeconds}
          max={limits.maxSeconds}
          step={timeStep}
          value={plan.seconds}
          onChange={seconds => onTry({ seconds })}
        />
        <Slider
          label={t('race.carbohydrate')}
          text={format.grams(plan.carbohydrateDayBefore)}
          min={0}
          max={limits.maxCarbohydrate}
          step={25}
          value={plan.carbohydrateDayBefore}
          onChange={carbohydrateDayBefore => onTry({ carbohydrateDayBefore })}
        />
        <Slider
          label={t('race.gels')}
          text={format.number(plan.gels)}
          min={0}
          max={limits.maxGels}
          step={1}
          value={plan.gels}
          onChange={gels => onTry({ gels })}
        />
      </div>
      <p>
        {suggested && suggestedSeconds ? (
          <>
            {t('race.suggested', {
              fast: format.finishTime(suggested.fast),
              slow: format.finishTime(suggested.slow),
            })}{' '}
            {plan.seconds === suggestedSeconds ? null : (
              <button type="button" className={shared.secondary} onClick={() => onTry({ seconds: suggestedSeconds })}>
                {t('race.suggestedUse', { time: format.finishTime(suggestedSeconds) })}
              </button>
            )}
          </>
        ) : (
          t('race.notSuggested')
        )}
      </p>
      {targetSeconds && target ? (
        <p>
          {t('race.target', { time: format.finishTime(targetSeconds) })}{' '}
          {plan.seconds === target || plan.seconds === targetSeconds ? null : (
            <button type="button" className={shared.secondary} onClick={() => onTry({ seconds: target })}>
              {t('race.suggestedUse', { time: format.finishTime(target) })}
            </button>
          )}
        </p>
      ) : null}
      <div className={styles.gelSize}>
        <TextField
          label={t('race.gelGrams')}
          inputMode="numeric"
          value={gelGrams}
          error={readGrams(gelGrams) === null ? t('race.gelGramsWrong') : undefined}
          onChange={event => {
            setGelGrams(event.target.value)
            const grams = readGrams(event.target.value)
            if (grams !== null) onTry({ gelGrams: grams })
          }}
        />
      </div>
      {children}
    </div>
  )
}

function readGrams(text: string): number | null {
  const grams = parseNumber(text, 5, 100)
  return grams !== null && Number.isInteger(grams) ? grams : null
}

interface SliderProps {
  label: string
  text: string
  /** For screen readers, when the text on screen would be read badly. */
  spokenText?: string
  min: number
  max: number
  step: number
  value: number
  onChange: (value: number) => void
}

function Slider({ label, text, spokenText = text, onChange, ...input }: SliderProps) {
  const id = useId()

  return (
    <div className={styles.slider}>
      <label htmlFor={id}>{label}</label>
      <span aria-hidden="true">{text}</span>
      <input
        {...input}
        id={id}
        type="range"
        aria-valuetext={spokenText}
        onChange={event => onChange(Number(event.target.value))}
      />
    </div>
  )
}
