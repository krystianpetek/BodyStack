import {
  MutationCache,
  QueryCache,
  QueryClient,
  useQuery,
  useQueryClient,
  type UseQueryResult,
} from '@tanstack/react-query'
import { getAccount, getConnections, getDay, getMonth } from '../api/bodyStackApi'
import { ApiError, problemOf } from '../api/client'
import type { Loadable } from '../ui/shared/loadable'
import { useTexts } from '../ui/texts'

const accountKey = ['account']

export function createQueryClient(): QueryClient {
  // The routes watch the account, so forgetting it sends the person to the sign-in page.
  const forgetEndedSession = (error: Error) => {
    if (problemOf(error).code === 'not_signed_in') client.setQueryData(accountKey, null)
  }

  const client: QueryClient = new QueryClient({
    queryCache: new QueryCache({ onError: forgetEndedSession }),
    mutationCache: new MutationCache({ onError: forgetEndedSession }),
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        // An answer with a reason will not change by asking again right away.
        retry: (failures, error) => failures < 1 && !(error instanceof ApiError),
      },
    },
  })
  return client
}

/** Asked again whenever the tab becomes active, because "today" may have changed since. */
export function useAccount() {
  return useQuery({
    queryKey: accountKey,
    queryFn: ({ signal }) => getAccount(signal),
    refetchOnWindowFocus: 'always',
  })
}

/** Call after signing in: nothing fetched for the previous account may stay. */
export function useAccountChanged() {
  const client = useQueryClient()

  return async () => {
    const account = await getAccount()
    client.removeQueries({ predicate: query => query.queryKey[0] !== accountKey[0] })
    client.setQueryData(accountKey, account)
  }
}

export function useDay(date: string) {
  const { language } = useTexts()
  return useQuery({ queryKey: ['day', date, language], queryFn: ({ signal }) => getDay(date, signal) })
}

export const monthKey = (month: string) => ['month', month]

export function useMonth(month: string) {
  return useQuery({ queryKey: monthKey(month), queryFn: ({ signal }) => getMonth(month, signal) })
}

export const connectionsKey = ['connections']

export function useConnections(enabled = true) {
  return useQuery({
    queryKey: connectionsKey,
    queryFn: ({ signal }) => getConnections(signal),
    enabled,
  })
}

export function toLoadable<T>({ data, error, refetch }: UseQueryResult<T>): Loadable<T> {
  if (data !== undefined) return { status: 'ready', data }
  if (error) return { status: 'failed', problem: problemOf(error), onRetry: () => void refetch() }
  return { status: 'loading' }
}
