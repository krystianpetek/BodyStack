import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { getHistoryImport, startHistoryImport, stopHistoryImport } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import type { HistoryImport } from '../api/contract'
import { createMonthHub } from '../api/monthHub'
import type { HistoryProps } from '../ui/account/HistorySection'
import { toLoadable } from './queries'

const historyKey = ['history-import']

/** Starts and stops fetching the whole history, and follows it live. */
export function useHistoryImport(enabled: boolean): HistoryProps {
  const client = useQueryClient()
  const history = useQuery({
    queryKey: historyKey,
    queryFn: ({ signal }) => getHistoryImport(signal),
    enabled,
    // Live messages can get lost, so the state is also asked for now and then.
    refetchInterval: query => (query.state.data?.status === 'running' ? 20_000 : false),
  })

  useEffect(() => {
    if (!enabled) return
    const hub = createMonthHub({
      onHistoryProgress: progress => {
        // An answer that is still on its way would be older than this message.
        void client.cancelQueries({ queryKey: historyKey })
        client.setQueryData<HistoryImport>(historyKey, progress)
      },
      onReconnected: () => void client.invalidateQueries({ queryKey: historyKey }),
    })
    // Without live messages the progress still arrives, only more slowly.
    hub.start().catch(() => {})

    return () => void hub.stop()
  }, [client, enabled])

  // Days and months opened before may have been filled in the meantime.
  const month = history.data?.month
  const status = history.data?.status
  useEffect(() => {
    void client.invalidateQueries({ queryKey: ['day'] })
    void client.invalidateQueries({ queryKey: ['month'] })
  }, [client, month, status])

  const change = useMutation({
    mutationFn: (apply: () => Promise<void>) => apply(),
    onSettled: () => client.invalidateQueries({ queryKey: historyKey }),
  })

  return {
    history: toLoadable(history),
    isSending: change.isPending,
    problem: change.error ? problemOf(change.error) : null,
    onStart: () => change.mutate(startHistoryImport),
    onStop: () => change.mutate(stopHistoryImport),
  }
}
