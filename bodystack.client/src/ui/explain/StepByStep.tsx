import { useState, type ReactNode } from 'react'
import { useTexts } from '../texts'
import styles from './explain.module.css'

export interface Step {
  /** One or two words for the button. */
  name: string
  title: ReactNode
  /** Sentences under the title. Those that do not apply are left out. */
  help?: (string | null | false | undefined)[]
  /** The same numbers as a list, for whoever wants every one of them. */
  list?: ReactNode
}

interface Props {
  steps: Step[]
  /** The picture stays in place while its parts change from step to step. */
  picture: (step: number) => ReactNode
}

export function StepByStep({ steps, picture }: Props) {
  const { t } = useTexts()
  const [chosen, setChosen] = useState(0)
  // Another day can have fewer steps.
  const index = Math.min(chosen, steps.length - 1)
  const { list } = steps[index]

  return (
    <>
      <div className={styles.words}>
        <div aria-live="polite">
          <StepWords {...steps[index]} />
        </div>
        {/* Invisible copies keep room for the longest step, so the buttons stay under the finger. */}
        {steps.map(step => (
          <div key={step.name} className={styles.room} aria-hidden="true">
            <StepWords {...step} />
          </div>
        ))}
      </div>
      {picture(index)}
      {steps.length > 1 ? (
        <div className={styles.steps} role="group" aria-label={t('explain.steps')}>
          {steps.map(({ name }, position) => (
            <button key={name} type="button" aria-pressed={position === index} onClick={() => setChosen(position)}>
              {position + 1}. {name}
            </button>
          ))}
        </div>
      ) : null}
      {list ? <div className={styles.list}>{list}</div> : null}
    </>
  )
}

function StepWords({ title, help = [] }: Step) {
  return (
    <>
      <h2 tabIndex={-1}>{title}</h2>
      {help.filter(Boolean).map((text, index) => (
        <p key={index}>{text}</p>
      ))}
    </>
  )
}
