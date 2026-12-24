import {
  MutationCache,
  QueryCache,
  QueryClient,
  queryOptions,
  useQuery,
  useQueryClient,
  type Query,
  type QueryKey,
  type UseQueryResult,
} from '@tanstack/react-query'
import {
  allowRetry,
  getAccount,
  getConnections,
  getDay,
  getMonth,
  getNightCheck,
  getWatchCheck,
  getWeights,
} from '../api/bodyStackApi'
import { ApiError, problemOf } from '../api/client'
import type { Account, DataSource, NightQuestion, Updates } from '../api/contract'
import type { Loadable } from '../ui/shared/loadable'
import { useTexts } from '../ui/texts'

/**
 * Asks again for what a change on the server has made old. Requests already on their way are dropped, because they may
 * have been answered before the change. Only invalidating would wait for such an answer, and keep it, when it is the first.
 */
export async function refetchChanged(client: QueryClient, queryKey: QueryKey) {
  await client.cancelQueries({ queryKey })
  await client.invalidateQueries({ queryKey })
}

/** Null for data that says nothing about it, and before the first answer. */
export function updatesOf(data: unknown): Updates | null {
  return (data as { updates?: Updates } | undefined)?.updates ?? null
}

export function isChecking(data: unknown, source?: DataSource): boolean {
  const checking = updatesOf(data)?.checking ?? []
  return source ? checking.includes(source) : checking.length > 0
}

/**
 * For pages that show what is stored while newer data is on its way. A live message says when it has come, see
 * `useLiveData`. Messages can get lost, so the page also asks now and then.
 */
export const followUpdates = {
  refetchInterval: ({ state }: { state: { data: unknown } }) => (isChecking(state.data) ? 5_000 : false),
  staleTime: ({ state }: Pick<Query, 'state'>) => (isChecking(state.data) ? 0 : 30_000),
} as const

/** A service that did not answer is left alone for a while, unless the person asks for it. */
async function retry(refetch: () => Promise<unknown>) {
  // Without the permission, asking again still does no harm.
  await allowRetry().catch(() => {})
  await refetch()
}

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
    queryFn: ({ client, queryKey, signal }) => getDay(date, language, isChecking(client.getQueryData(queryKey)), signal),
    ...followUpdates,
    // Keeps the day on screen while its food names arrive in another language.
    placeholderData: previous => (previous?.date === date ? previous : undefined),
  })
}

export const monthKey = (month: string) => ['month', month]

export function useMonth(month: string) {
  return useQuery({ queryKey: monthKey(month), queryFn: ({ signal }) => getMonth(month, signal), ...followUpdates })
}

export function useNightCheck({ cause, effect }: NightQuestion) {
  return useQuery({
    queryKey: ['nightCheck', cause, effect],
    queryFn: ({ signal }) => getNightCheck({ cause, effect }, signal),
    ...followUpdates,
    // The last answer stays, greyed out, so the page does not jump while the next one is on its way.
    placeholderData: previous => previous,
  })
}

export const watchCheckKey = ['watchCheck']

export function useWatchCheck(weeks: number) {
  return useQuery({
    queryKey: [...watchCheckKey, weeks],
    queryFn: ({ signal }) => getWatchCheck(weeks, signal),
    ...followUpdates,
    placeholderData: previous => previous,
  })
}

export const weightsKey = ['weights']

export function useWeights() {
  return useQuery({ queryKey: weightsKey, queryFn: ({ signal }) => getWeights(signal) })
}

export const planKey = ['racePlan']

export const connectionsKey = ['connections']

export function useConnections(enabled = true) {
  return useQuery({
    queryKey: connectionsKey,
    queryFn: ({ signal }) => getConnections(signal),
    enabled,
    // A live message says when something has come, but messages can get lost.
    refetchInterval: ({ state }) => (state.data?.some(connection => connection.isChecking) ? 5_000 : false),
  })
}

export function toLoadable<T>({ data, error, refetch }: UseQueryResult<T>): Loadable<T> {
  if (data !== undefined) return { status: 'ready', data }
  if (error) {
    const problem = problemOf(error)
    const onRetry = () => void (problem.code === 'service_unavailable' ? retry(refetch) : refetch())
    return { status: 'failed', problem, onRetry }
  }
  return { status: 'loading' }
}
