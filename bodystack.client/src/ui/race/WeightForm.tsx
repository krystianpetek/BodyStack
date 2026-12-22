import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { paths } from '../../app/paths'
import { BusyButton } from '../shared/BusyButton'
import { parseNumber } from '../shared/parseNumber'
import { ProblemMessage } from '../shared/ProblemMessage'
import shared from '../shared/shared.module.css'
import { TextField } from '../shared/TextField'
import { useTexts } from '../texts'
import type { Sending } from './RacePage'
import styles from './RacePage.module.css'

/** Nothing can be worked out without the body mass, so this takes the place of the answer. */
export function WeightForm({ isSending, problem, onSave }: Sending & { onSave: (kilograms: number) => void }) {
  const { t } = useTexts()
  const [text, setText] = useState('')
  const [isWrong, setIsWrong] = useState(false)

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    const kilograms = parseNumber(text, 20, 400)
    setIsWrong(kilograms === null)
    if (kilograms === null) event.currentTarget.querySelector('input')?.focus()
    else onSave(kilograms)
  }

  return (
    <form className={styles.empty} onSubmit={submit} noValidate>
      <h2>{t('race.weight.title')}</h2>
      <p>{t('race.weight.help')}</p>
      <TextField
        label={t('race.weight.field')}
        inputMode="decimal"
        value={text}
        error={isWrong ? t('race.weight.wrong') : undefined}
        onChange={event => setText(event.target.value)}
      />
      {problem ? <ProblemMessage problem={problem} /> : null}
      <div className={shared.actions}>
        <BusyButton isBusy={isSending} busyText={t('race.saving')}>
          {t('race.weight.save')}
        </BusyButton>
        <Link className={shared.secondary} to={paths.connections}>
          {t('problems.openConnections')}
        </Link>
      </div>
    </form>
  )
}
