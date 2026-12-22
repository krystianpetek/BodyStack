import { useMutation } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { openDemo } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import { paths } from './paths'
import { useFetchAccount } from './queries'

export function useOpenDemo() {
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
    onSuccess: () => navigate(paths.days),
  })

  return {
    onOpenDemo: () => mutate(),
    isOpeningDemo: isPending,
    demoProblem: error ? problemOf(error) : null,
  }
}
