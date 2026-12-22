import { useMutation } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { openDemo } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import { paths } from './paths'
import { useAccountChanged } from './queries'

export function useOpenDemo() {
  const navigate = useNavigate()
  const accountChanged = useAccountChanged()
  const { mutate, isPending, error } = useMutation({
    mutationFn: async () => {
      await openDemo()
      await accountChanged()
    },
    onSuccess: () => navigate(paths.days),
  })

  return {
    onOpenDemo: () => mutate(),
    isOpeningDemo: isPending,
    demoProblem: error ? problemOf(error) : null,
  }
}
