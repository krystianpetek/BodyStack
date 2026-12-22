import { handleApiResponse } from './errorHandling'

export type DailyTrackingEntry = {
  date: string
  steps: number | null
  calories: number | null
  burned: number | null
  sleepNightHours: number | null
  bodyweight: number | null
  note: string | null
}

export async function downloadTrackingCsv(args: {
  sttAuthorization: string
  from?: string
  to?: string
}): Promise<void> {
  const params = new URLSearchParams()
  params.set('format', 'csv')
  if (args.from) params.set('from', args.from)
  if (args.to) params.set('to', args.to)

  const res = await fetch(`/api/tracking/export?${params.toString()}`, {
    method: 'GET',
    headers: {
      sttauthorization: args.sttAuthorization,
    },
  })

  if (!res.ok) {
    throw new Error(`Failed to download CSV: ${res.status} ${res.statusText}`)
  }

  const blob = await res.blob()
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = `bodystack-tracking-${new Date().toISOString().slice(0, 10)}.csv`
  a.click()
  URL.revokeObjectURL(url)
}

export async function getTrackingExport(args: {
  sttAuthorization: string
  from?: string
  to?: string
}): Promise<DailyTrackingEntry[]> {
  const params = new URLSearchParams()
  if (args.from) params.set('from', args.from)
  if (args.to) params.set('to', args.to)

  const url = `/api/tracking/export${params.toString() ? `?${params.toString()}` : ''}`

  const res = await fetch(url, {
    method: 'GET',
    headers: {
      sttauthorization: args.sttAuthorization,
    },
  })

  return handleApiResponse<DailyTrackingEntry[]>(res)
}

export async function syncTrackingToNotion(args: {
  sttAuthorization: string
  from?: string
  to?: string
}): Promise<{ synced: number }> {
  const params = new URLSearchParams()
  if (args.from) params.set('from', args.from)
  if (args.to) params.set('to', args.to)

  const url = `/api/notion/sync${params.toString() ? `?${params.toString()}` : ''}`

  const res = await fetch(url, {
    method: 'POST',
    headers: {
      sttauthorization: args.sttAuthorization,
    },
  })

  return handleApiResponse<{ synced: number }>(res)
}