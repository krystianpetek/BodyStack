import { useMutation } from '@tanstack/react-query'
import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { signOut } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import { AppShell } from '../ui/shared/AppShell'
import { ProblemMessage } from '../ui/shared/ProblemMessage'
import { UpdateLine } from '../ui/shared/UpdateLine'
import { paths } from './paths'
import { useAccount } from './queries'
import type { SignInState } from './SignInScreen'
import { useLiveData } from './useLiveData'

/** Lets only signed-in people and demo visitors through, and gives the screens their account. */
export function SignedInLayout() {
  const { pathname, search } = useLocation()
  const { data: account, error, refetch } = useAccount()
  const signingOut = useMutation({
    mutationFn: signOut,
    // Loading the page anew leaves nothing of the account in memory.
    onSuccess: () => window.location.assign(paths.home),
  })

  if (account === null) {
    return <Navigate to={paths.signIn} replace state={{ returnTo: pathname + search } satisfies SignInState} />
  }
  if (account === undefined) {
    return (
      <AppShell account={null}>
        {error ? <ProblemMessage problem={problemOf(error)} onRetry={() => void refetch()} /> : null}
      </AppShell>
    )
  }
  return (
    <AppShell account={account} onSignOut={() => signingOut.mutate()}>
      {signingOut.error ? <ProblemMessage problem={problemOf(signingOut.error)} /> : null}
      {account.isDemo ? null : <LiveUpdateLine />}
      {/* The key starts the screens afresh when another account signs in from another tab. */}
      <Outlet key={account.email} context={account} />
    </AppShell>
  )
}

/** A component of its own, so that a change in it does not draw the whole page again. */
function LiveUpdateLine() {
  return <UpdateLine {...useLiveData()} />
}
