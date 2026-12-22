import { useId } from 'react'
import {
  checkCauses,
  checkEffects,
  type CheckCause,
  type CheckEffect,
  type NightCheck,
  type NightQuestion,
} from '../../api/contract'
import { effectValue, nightSentence } from '../sentences/checkSentence'
import { Facts, type Fact } from '../shared/Facts'
import type { Loadable } from '../shared/loadable'
import { ProblemMessage } from '../shared/ProblemMessage'
import { useTexts } from '../texts'
import { Answer } from './Answer'
import styles from './check.module.css'
import { CheckHeading } from './CheckHeading'
import { NightsChart } from './NightsChart'

interface Props {
  question: NightQuestion
  check: Loadable<NightCheck>
  /** The answer on the screen is still the one to the previous question. */
  isUpdating?: boolean
  onAsk: (question: NightQuestion) => void
}

export function QuestionPage({ question, check, isUpdating = false, onAsk }: Props) {
  const { t } = useTexts()

  return (
    <>
      <CheckHeading part="question" />
      <Question question={question} onAsk={onAsk} />
      {check.status === 'loading' ? (
        <>
          <p role="status">{t('check.loading')}</p>
          <div className={styles.skeleton} />
        </>
      ) : null}
      {check.status === 'failed' ? <ProblemMessage problem={check.problem} onRetry={check.onRetry} /> : null}
      {check.status === 'ready' ? (
        <div className={isUpdating ? styles.updating : undefined} aria-busy={isUpdating}>
          <Result check={check.data} />
        </div>
      ) : null}
    </>
  )
}

function Question({ question, onAsk }: Pick<Props, 'question' | 'onAsk'>) {
  const { t } = useTexts()

  return (
    <fieldset className={styles.question}>
      <legend>{t('check.question')}</legend>
      <span aria-hidden="true">{t('check.does')}</span>
      <select
        aria-label={t('check.causeLabel')}
        value={question.cause}
        onChange={event => onAsk({ ...question, cause: event.target.value as CheckCause })}
      >
        {checkCauses.map(cause => (
          <option key={cause} value={cause}>
            {t(`check.causes.${cause}`)}
          </option>
        ))}
      </select>
      <span aria-hidden="true">{t('check.change')}</span>
      <select
        aria-label={t('check.effectLabel')}
        value={question.effect}
        onChange={event => onAsk({ ...question, effect: event.target.value as CheckEffect })}
      >
        {checkEffects.map(effect => (
          <option key={effect} value={effect}>
            {t(`check.effects.${effect}`)}
          </option>
        ))}
      </select>
    </fieldset>
  )
}

function Result({ check }: { check: NightCheck }) {
  const { t, language } = useTexts()

  return (
    <>
      <Answer sentence={nightSentence(check, language)}>
        {check.answer === 'difference' ? t('check.notProof') : null}
      </Answer>
      {check.nights.length > 0 ? (
        <>
          <NightsChart check={check} />
          <NightsTable check={check} />
        </>
      ) : null}
      <Explanation check={check} />
    </>
  )
}

function NightsTable({ check }: { check: NightCheck }) {
  const { t, format, language } = useTexts()

  return (
    <details className={styles.table}>
      <summary>{t('check.table')}</summary>
      <div className={styles.scroll} tabIndex={0} role="region" aria-label={t('check.table')}>
        <table>
          <thead>
            <tr>
              <th scope="col">{t('check.date')}</th>
              <th scope="col">{t('check.group')}</th>
              <th scope="col">{t(`check.effects.${check.effect}`)}</th>
            </tr>
          </thead>
          <tbody>
            {[...check.nights].reverse().map(night => (
              <tr key={night.date}>
                <th scope="row">{format.fullDate(night.date)}</th>
                <td>{night.after ? t(`check.groups.${check.cause}`) : t('check.otherNights')}</td>
                <td>{effectValue(check.effect, night.value, format, language)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </details>
  )
}

function Explanation({ check }: { check: NightCheck }) {
  const { t, format } = useTexts()
  const headingId = useId()
  const leftOut = check.leftOut.reduce((sum, { nights }) => sum + nights, 0)
  const reasons: Fact[] = check.leftOut.map(({ reason, nights }) => [t(`check.reasons.${reason}`), format.number(nights)])

  return (
    <section className={styles.explanation} aria-labelledby={headingId}>
      <h2 id={headingId}>{t('check.howTitle')}</h2>
      <div className={styles.columns}>
        <div className={styles.paragraphs}>
          <p>
            {t('check.period', { from: format.fullDate(check.from), to: format.fullDate(check.to) })} <Definition check={check} />
          </p>
          <p>{t('check.neighbours')}</p>
          <p>{t('check.manyQuestions', { questions: check.questions })}</p>
        </div>
        <div className={styles.paragraphs}>
          <h3>{leftOut > 0 ? t('check.leftOut', { nights: format.number(leftOut) }) : t('check.nothingLeftOut')}</h3>
          {leftOut > 0 ? <Facts facts={reasons} /> : null}
        </div>
      </div>
    </section>
  )
}

/** What exactly counts as the thing the question is about. */
function Definition({ check: { cause, hardWorkout } }: { check: NightCheck }) {
  const { t, format } = useTexts()

  if (cause !== 'hardWorkout') return t(`check.definitions.${cause}`)
  if (hardWorkout === null) return t('check.hard.unknown')
  return t(`check.hard.${hardWorkout.measure}`, {
    limit: format.number(hardWorkout.atLeast),
    workouts: format.number(hardWorkout.workouts),
  })
}
