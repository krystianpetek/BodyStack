import { useMutation } from '@tanstack/react-query'
import { Navigate, useLocation } from 'react-router-dom'
import { signIn } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import { SignInPage } from '../ui/account/SignInPage'
import { AppShell } from '../ui/shared/AppShell'
import { useTexts } from '../ui/texts'
import { paths } from './paths'
import { useAccount, useAccountChanged } from './queries'
import { useOpenDemo } from './useOpenDemo'
import { usePageTitle } from './usePageTitle'

/** Where the person was when the app asked them to sign in. */
export interface SignInState {
  returnTo: string
}

export function SignInScreen() {
  const { t } = useTexts()
  const returnTo = (useLocation().state as SignInState | null)?.returnTo
  const { data: account } = useAccount()
  const accountChanged = useAccountChanged()
  const demo = useOpenDemo()
  usePageTitle(t('signIn.title'))

  const { mutate, isPending, error } = useMutation({
    mutationFn: async (credentials: { email: string; password: string }) => {
      await signIn(credentials)
      await accountChanged()
    },
  })

  if (account?.isDemo === false) return <Navigate to={returnTo ?? paths.days} replace />

  return (
    <AppShell account={account ?? null}>
      <SignInPage
        onSignIn={credentials => mutate(credentials)}
        isSending={isPending}
        problem={error ? problemOf(error) : demo.demoProblem}
        isReturning={returnTo !== undefined}
        onOpenDemo={account ? undefined : demo.onOpenDemo}
        isOpeningDemo={demo.isOpeningDemo}
      />
    </AppShell>
  )
}
