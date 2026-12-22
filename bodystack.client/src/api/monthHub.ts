import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { ApiError } from './client'
import type { RecalculationProgress } from './contract'

interface Listeners {
  onProgress: (progress: RecalculationProgress) => void
  onDayReady: (date: string) => void
  /** The connection came back, but messages sent in between are lost. */
  onReconnected: () => void
  onLost: () => void
}

/** Live messages about recalculating a month. The server decides whose messages arrive here. */
export function createMonthHub({ onProgress, onDayReady, onReconnected, onLost }: Listeners) {
  const connection = new HubConnectionBuilder()
    .withUrl('/hubs/months')
    .withAutomaticReconnect()
    .configureLogging(LogLevel.None)
    .build()

  connection.on('Progress', onProgress)
  connection.on('DayReady', (message: { date: string }) => onDayReady(message.date))
  connection.onreconnected(onReconnected)
  connection.onclose(error => {
    if (error) onLost()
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
