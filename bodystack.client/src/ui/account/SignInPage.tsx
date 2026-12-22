import type { Problem } from '../../api/contract'
import { BusyButton } from '../shared/BusyButton'
import { ProblemMessage } from '../shared/ProblemMessage'
import { TextField } from '../shared/TextField'
import { useTexts } from '../texts'
import styles from './account.module.css'
import { useFormFields } from './useFormFields'

interface Props {
  onSignIn: (credentials: { email: string; password: string }) => void
  isSending: boolean
  problem: Problem | null
  /** Someone was sent here from another page and will go back to it. */
  isReturning?: boolean
  onOpenDemo?: () => void
  isOpeningDemo?: boolean
}

export function SignInPage({
  onSignIn,
  isSending,
  problem,
  isReturning = false,
  onOpenDemo,
  isOpeningDemo = false,
}: Props) {
  const { t } = useTexts()
  const { submit, field } = useFormFields({ email: '', password: '' }, onSignIn)

  return (
    <>
      <h1 className={styles.title}>{t('signIn.title')}</h1>
      <p className={styles.help}>{t(isReturning ? 'signIn.returning' : 'signIn.help')}</p>
      <form className={styles.form} onSubmit={submit} noValidate>
        {problem ? <ProblemMessage problem={problem} /> : null}
        <TextField
          {...field('email', t('signIn.emailRequired'))}
          label={t('signIn.email')}
          type="email"
          autoComplete="username"
        />
        <TextField
          {...field('password', t('signIn.passwordRequired'))}
          label={t('signIn.password')}
          type="password"
          autoComplete="current-password"
        />
        <BusyButton isBusy={isSending} busyText={t('signIn.sending')}>
          {t('signIn.submit')}
        </BusyButton>
      </form>
      {onOpenDemo ? (
        <p className={styles.demo}>
          {t('signIn.noAccount')}{' '}
          <BusyButton
            variant="secondary"
            isBusy={isOpeningDemo}
            busyText={t('landing.openingDemo')}
            onClick={onOpenDemo}
          >
            {t('landing.openDemo')}
          </BusyButton>
        </p>
      ) : null}
    </>
  )
}
