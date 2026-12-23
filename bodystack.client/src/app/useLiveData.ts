import { useMutation, useQueryClient, type Query, type QueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useSyncExternalStore } from 'react'
import { allowRetry } from '../api/bodyStackApi'
import type { DataSource, FetchEnded, Updates } from '../api/contract'
import { createMonthHub } from '../api/monthHub'
import { connectionsKey, isChecking, refetchChanged, updatesOf, weightsKey } from './queries'

const sources: DataSource[] = ['meals', 'watch', 'intervals']

/** Brings newer data onto the open page as soon as it is there, and says how that is going. */
export function useLiveData() {
  const client = useQueryClient()

  useEffect(() => {
    // Whatever ended while no message could arrive is found out by asking.
    const catchUp = () => void refetchWhere(client, query => isChecking(query.state.data))
    const hub = createMonthHub({ onFetched: fetch => void showNewer(client, fetch), onReconnected: catchUp })
    // Without live messages the pages still ask now and then.
    hub.start().then(catchUp, () => {})

    return () => void hub.stop()
  }, [client])

  const retrying = useMutation({
    mutationFn: allowRetry,
    onSettled: () => refetchWhere(client, query => (updatesOf(query.state.data)?.failed.length ?? 0) > 0),
  })

  return { updates: useShownUpdates(client), onRetry: () => retrying.mutate() }
}

async function showNewer(client: QueryClient, { source, date }: FetchEnded) {
  await Promise.all([
    refetchWhere(client, ({ queryKey, state }) => {
      const isAbout = date === null || queryKey[0] !== 'day' || queryKey[1] === date
      // An answer that is still on its way may have been given before the fetch ended.
      return isAbout && (isChecking(state.data, source) || (updatesOf(state.data) !== null && state.fetchStatus === 'fetching'))
    }),
    refetchChanged(client, connectionsKey),
    source === 'intervals' ? refetchChanged(client, weightsKey) : null,
  ])
  // Pages that are not open now ask again when they are opened.
  await client.invalidateQueries({
    predicate: ({ queryKey }) => queryKey[0] === 'month' || queryKey[0] === 'year',
    refetchType: 'none',
  })
}

async function refetchWhere(client: QueryClient, predicate: (query: Query) => boolean) {
  // Cancelling changes what the predicate sees, so the choice is made once.
  const chosen = new Set(client.getQueryCache().findAll({ predicate }))
  const filters = { predicate: (query: Query) => chosen.has(query) }
  await client.cancelQueries(filters)
  await client.invalidateQueries(filters)
}

/** What the queries on the open page say, put together. */
function useShownUpdates(client: QueryClient): Updates {
  const cache = client.getQueryCache()
  const subscribe = useCallback((onChange: () => void) => cache.subscribe(onChange), [cache])
  const text = useSyncExternalStore(subscribe, () => {
    const shown = cache.findAll({ type: 'active' }).map(query => updatesOf(query.state.data))
    const those = (kind: keyof Updates) => sources.filter(source => shown.some(updates => updates?.[kind].includes(source)))
    return JSON.stringify({ checking: those('checking'), failed: those('failed'), expired: those('expired') })
  })
  return JSON.parse(text) as Updates
}
