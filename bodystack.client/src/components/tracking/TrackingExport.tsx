import { useEffect, useState } from 'react'
import Card from '../ui/Card'
import Badge from '../ui/Badge'
import { downloadTrackingCsv, getTrackingExport, syncTrackingToNotion, type DailyTrackingEntry } from '../../api/trackingApi'
import { useIntegrationsAuth } from '../../hooks/useIntegrationsAuth'

export function TrackingExport() {
  const auth = useIntegrationsAuth()
  const [data, setData] = useState<DailyTrackingEntry[] | null>(null)
  const [isLoading, setIsLoading] = useState(false)
  const [downloading, setDownloading] = useState(false)
  const [syncing, setSyncing] = useState(false)
  const [syncResult, setSyncResult] = useState<{ synced: number } | null>(null)
  const [error, setError] = useState<string | null>(null)

  const sttAuthorization = auth.getSuuntoKey()

  const loadData = async () => {
    if (!sttAuthorization) return
    setIsLoading(true)
    setError(null)
    try {
      const entries = await getTrackingExport({ sttAuthorization })
      setData(entries)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to load tracking data')
    } finally {
      setIsLoading(false)
    }
  }

  const handleDownloadCsv = async () => {
    if (!sttAuthorization) return
    setDownloading(true)
    setError(null)
    try {
      await downloadTrackingCsv({ sttAuthorization })
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to download CSV')
    } finally {
      setDownloading(false)
    }
  }

  const handleSyncToNotion = async () => {
    if (!sttAuthorization) return
    setSyncing(true)
    setError(null)
    setSyncResult(null)
    try {
      const result = await syncTrackingToNotion({ sttAuthorization })
      setSyncResult(result)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to sync to Notion')
    } finally {
      setSyncing(false)
    }
  }

  useEffect(() => {
    void loadData()
  }, []) // eslint-disable-line react-hooks/exhaustive-deps

  return (
    <div className="space-y-6">
      <Card title="Daily Tracking Export" headerRight={<Badge variant="ready">14 days</Badge>}>
        <div className="space-y-4">
          <p className="text-sm text-slate-600 dark:text-slate-400">
            Combined data from Suunto (steps, burned, sleep) and Fitatu (calories) for the last 14 days.
            Bodyweight and note columns are empty for you to fill in later (e.g. in Notion).
          </p>

          <div className="flex flex-wrap gap-3">
            <button
              type="button"
              onClick={() => void handleDownloadCsv()}
              disabled={!sttAuthorization || downloading}
              className="rounded-xl bg-slate-900 px-4 py-2 text-sm font-semibold text-white shadow-sm transition-colors hover:bg-slate-800 disabled:opacity-50 dark:bg-white dark:text-slate-900 dark:hover:bg-slate-100"
            >
              {downloading ? 'Downloading…' : 'Download CSV'}
            </button>
            <button
              type="button"
              onClick={() => void handleSyncToNotion()}
              disabled={!sttAuthorization || syncing}
              className="rounded-xl bg-fuchsia-600 px-4 py-2 text-sm font-semibold text-white shadow-sm transition-colors hover:bg-fuchsia-700 disabled:opacity-50"
            >
              {syncing ? 'Syncing…' : 'Sync to Notion'}
            </button>
          </div>

          {syncResult && (
            <div className="rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-800 dark:border-emerald-800 dark:bg-emerald-950 dark:text-emerald-200">
              Synced {syncResult.synced} days to Notion.
            </div>
          )}

          {error && (
            <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800 dark:border-rose-800 dark:bg-rose-950 dark:text-rose-200">
              {error}
            </div>
          )}
        </div>
      </Card>

      {isLoading && (
        <div className="text-sm text-slate-500 dark:text-slate-400">Loading tracking data…</div>
      )}

      {data && data.length > 0 && (
        <Card title="Preview">
          <div className="overflow-x-auto">
            <table className="min-w-full border-separate border-spacing-0 text-left text-sm">
              <thead>
                <tr className="text-xs font-semibold text-slate-500 dark:text-slate-400">
                  <th className="px-3 py-2">Date</th>
                  <th className="px-3 py-2 text-right">Steps</th>
                  <th className="px-3 py-2 text-right">Calories</th>
                  <th className="px-3 py-2 text-right">Burned</th>
                  <th className="px-3 py-2 text-right">Sleep (h)</th>
                  <th className="px-3 py-2 text-right">Weight</th>
                  <th className="px-3 py-2">Note</th>
                </tr>
              </thead>
              <tbody>
                {data.map(e => (
                  <tr key={e.date} className="border-t border-slate-200 dark:border-slate-800">
                    <td className="px-3 py-2 font-medium">{e.date}</td>
                    <td className="px-3 py-2 text-right tabular-nums">{e.steps != null ? e.steps.toLocaleString() : '—'}</td>
                    <td className="px-3 py-2 text-right tabular-nums">{e.calories != null ? e.calories.toFixed(0) : '—'}</td>
                    <td className="px-3 py-2 text-right tabular-nums">{e.burned != null ? e.burned.toFixed(0) : '—'}</td>
                    <td className="px-3 py-2 text-right tabular-nums">{e.sleepNightHours != null ? e.sleepNightHours.toFixed(2) : '—'}</td>
                    <td className="px-3 py-2 text-right tabular-nums">{e.bodyweight != null ? e.bodyweight.toFixed(1) : '—'}</td>
                    <td className="px-3 py-2 text-slate-500 dark:text-slate-400">{e.note ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      )}
    </div>
  )
}