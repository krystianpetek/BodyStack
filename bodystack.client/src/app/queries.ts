import {
  MutationCache,
  QueryCache,
  QueryClient,
  queryOptions,
  useQuery,
  useQueryClient,
  type UseQueryResult,
} from '@tanstack/react-query'
import { getAccount, getConnections, getDay, getMonth } from '../api/bodyStackApi'
import { ApiError, problemOf } from '../api/client'
import type { Account } from '../api/contract'
import type { Loadable } from '../ui/shared/loadable'
import { useTexts } from '../ui/texts'

const accountKey = ['account']

const accountQuery = queryOptions({
  queryKey: accountKey,
  queryFn: async ({ client, signal }) => {
    const account = await getAccount(signal)
    // Someone may have signed in from another tab. Nothing fetched for the previous account may stay.
    if (client.getQueryData<Account | null>(accountKey)?.email !== account?.email) {
      client.removeQueries({ predicate: query => query.queryKey[0] !== accountKey[0] })
    }
    return account
  },
})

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
  return useQuery({ ...accountQuery, refetchOnWindowFocus: 'always' })
}

/** Asks for the account again, for example after signing in. */
export function useFetchAccount() {
  const client = useQueryClient()
  return () => client.fetchQuery({ ...accountQuery, staleTime: 0 })
}

export function useDay(date: string) {
  const { language } = useTexts()
  return useQuery({
    queryKey: ['day', date, language],
    queryFn: ({ signal }) => getDay(date, language, signal),
    // Keeps the day on screen while its food names arrive in another language.
    placeholderData: previous => (previous?.date === date ? previous : undefined),
  })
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
