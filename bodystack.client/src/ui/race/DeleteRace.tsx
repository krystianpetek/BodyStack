import { useEffect, useRef, useState } from 'react'
import { BusyButton } from '../shared/BusyButton'
import { ProblemMessage } from '../shared/ProblemMessage'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import type { Sending } from './RacePage'
import styles from './RacePage.module.css'

/** Asks once more, because a deleted race cannot be brought back. */
export function DeleteRace({ name, isSending, problem, onDelete }: Sending & { name: string; onDelete: () => void }) {
  const { t } = useTexts()
  const [isAsking, setIsAsking] = useState(false)
  const question = useRef<HTMLParagraphElement>(null)

  useEffect(() => {
    if (isAsking) question.current?.focus()
  }, [isAsking])

  return (
    <div className={styles.delete}>
      {isAsking ? (
        <>
          <p ref={question} tabIndex={-1}>
            {t('race.deleteSure', { name })}
          </p>
          <div className={shared.actions}>
            <BusyButton isBusy={isSending} busyText={t('race.deleting')} onClick={onDelete}>
              {t('race.deleteYes')}
            </BusyButton>
            <button type="button" className={shared.secondary} onClick={() => setIsAsking(false)}>
              {t('race.deleteNo')}
            </button>
          </div>
        </>
      ) : (
        <button type="button" className={shared.secondary} onClick={() => setIsAsking(true)}>
          {t('race.delete')}
        </button>
      )}
      {problem ? <ProblemMessage problem={problem} /> : null}
    </div>
  )
}
