import { useMutation } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { openDemo } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import { paths } from './paths'
import { useFetchAccount } from './queries'

/** @param returnTo The page to show in the demo, when the visitor came for a certain one. */
export function useOpenDemo(returnTo: string = paths.days) {
  const navigate = useNavigate()
  const fetchAccount = useFetchAccount()
  const { mutate, isPending, error } = useMutation({
    mutationFn: async () => {
      // Opening the demo would sign a person out of their own account, so they go to their own day instead.
      const account = await fetchAccount()
      if (account?.isDemo === false) return
      await openDemo()
      await fetchAccount()
    },
    onSuccess: () => navigate(returnTo),
  })

  return {
    onOpenDemo: () => mutate(),
    isOpeningDemo: isPending,
    demoProblem: error ? problemOf(error) : null,
  }
}
