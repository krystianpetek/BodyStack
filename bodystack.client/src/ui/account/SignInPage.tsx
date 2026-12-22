import type { Problem } from '../contract'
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
}

export function SignInPage({ onSignIn, isSending, problem }: Props) {
  const { t } = useTexts()
  const { submit, field } = useFormFields({ email: '', password: '' }, onSignIn)

  return (
    <>
      <h1 className={styles.title}>{t('signIn.title')}</h1>
      <p className={styles.help}>{t('signIn.help')}</p>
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
    </>
  )
}
