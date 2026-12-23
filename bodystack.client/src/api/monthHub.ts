import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { ApiError } from './client'
import type { FetchEnded, HistoryImport, RecalculationProgress } from './contract'

interface Listeners {
  onProgress?: (progress: RecalculationProgress) => void
  onDayReady?: (date: string) => void
  onHistoryProgress?: (progress: HistoryImport) => void
  onFetched?: (fetch: FetchEnded) => void
  /** The connection came back, but messages sent in between are lost. */
  onReconnected: () => void
  onLost?: () => void
}

/** Live messages about recalculating a month, fetching the history and newer data. The server decides whose messages arrive here. */
export function createMonthHub({ onProgress, onDayReady, onHistoryProgress, onFetched, onReconnected, onLost }: Listeners) {
  const connection = new HubConnectionBuilder()
    .withUrl('/hubs/months')
    .withAutomaticReconnect()
    .configureLogging(LogLevel.None)
    .build()

  // SignalR complains about messages that nobody listens to, so every one has a listener.
  connection.on('Progress', (progress: RecalculationProgress) => onProgress?.(progress))
  connection.on('DayReady', (message: { date: string }) => onDayReady?.(message.date))
  connection.on('HistoryProgress', (progress: HistoryImport) => onHistoryProgress?.(progress))
  connection.on('Fetched', (fetch: FetchEnded) => onFetched?.(fetch))
  connection.onreconnected(onReconnected)
  connection.onclose(error => {
    if (error) onLost?.()
  })

  let starting: Promise<void> | null = null

  /** Resolves when messages can arrive. Safe to call again after a failure. */
  const start = async () => {
    if (connection.state === HubConnectionState.Connected) return
    starting ??= connection.start().finally(() => {
      starting = null
    })
    try {
      await starting
    } catch {
      throw new ApiError({ code: 'network_error' })
    }
  }

  return { start, stop: () => connection.stop() }
}
