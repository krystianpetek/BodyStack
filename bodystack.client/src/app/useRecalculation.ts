import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { recalculateMonth } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import type { RecalculationProgress } from '../api/contract'
import { createMonthHub } from '../api/monthHub'
import { isRunning } from '../ui/month/recalculation'
import { monthKey } from './queries'

/** Starts recalculating a month and follows it live, redrawing the month as its days arrive. */
export function useRecalculation(month: string) {
  const client = useQueryClient()
  const [progress, setProgress] = useState<RecalculationProgress | null>(null)
  const hub = useRef<ReturnType<typeof createMonthHub> | null>(null)

  useEffect(() => {
    // Null when the recalculation started before this page was opened.
    let readyDays: number | null = null

    const monthHub = createMonthHub({
      onProgress: next => {
        if (next.done === 0) readyDays = 0
        const isFinished = next.error === null && next.done === next.total
        const isPartial = isFinished && readyDays !== null && readyDays < next.total
        setProgress(isPartial ? { ...next, error: 'month_partly_recalculated' } : next)
        if (!isRunning(next)) void client.invalidateQueries({ queryKey: ['month'] })
        if (isFinished) void client.invalidateQueries({ queryKey: ['day'] })
      },
      onDayReady: date => {
        if (readyDays !== null) readyDays++
        // Skips the days that arrive while the month is already being fetched.
        void client.invalidateQueries({ queryKey: monthKey(date.slice(0, 7)) }, { cancelRefetch: false })
      },
      onReconnected: () => {
        setProgress(null)
        void client.invalidateQueries({ queryKey: ['month'] })
      },
      onLost: () =>
        setProgress(current => (isRunning(current) ? { ...current, error: 'network_error' } : current)),
    })
    hub.current = monthHub
    // A failure here only matters once the person starts a recalculation, which tries again.
    monthHub.start().catch(() => {})

    return () => void monthHub.stop()
  }, [client])

  const { mutate } = useMutation({
    mutationFn: async (requestedMonth: string) => {
      setProgress({ month: requestedMonth, done: 0, total: 0, error: null })
      await hub.current?.start()
      await recalculateMonth(requestedMonth)
    },
    onError: (error, requestedMonth) =>
      setProgress({ month: requestedMonth, done: 0, total: 0, error: problemOf(error).code }),
  })

  return {
    recalculation: progress?.month === month ? progress : null,
    recalculate: () => mutate(month),
  }
}
