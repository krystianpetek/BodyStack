import { ApiError, getJson, request } from './client'
import type { Account, Connection, DayView, HistoryImport, MonthView, Service } from './contract'

/** Null when nobody is signed in. Also brings the CSRF token that every change needs. */
export async function getAccount(signal?: AbortSignal): Promise<Account | null> {
  try {
    return await getJson<Account>('/api/account', { signal })
  } catch (error) {
    if (error instanceof ApiError && error.problem.code === 'not_signed_in') return null
    throw error
  }
}

export async function signIn(credentials: { email: string; password: string }) {
  try {
    await request('/api/account/sign-in', { method: 'POST', body: credentials })
  } catch (error) {
    if (error instanceof ApiError && error.problem.code === 'not_signed_in') {
      throw new ApiError({ code: 'invalid_credentials' })
    }
    throw error
  }
}

export async function signOut() {
  await request('/api/account/sign-out', { method: 'POST' })
}

/** Signs the visitor in to the demo account. */
export async function openDemo() {
  await request('/api/demo', { method: 'POST' })
}

/** The demo names its meals and food in the given language. */
export function getDay(date: string, language: string, signal?: AbortSignal) {
  return getJson<DayView>(`/api/days/${date}`, { signal, headers: { 'Accept-Language': language } })
}

export function getMonth(month: string, signal?: AbortSignal) {
  return getJson<MonthView>(`/api/months/${month}`, { signal })
}

/** Only starts the work. Progress arrives through the month hub. */
export async function recalculateMonth(month: string) {
  await request(`/api/months/${month}/recalculate`, { method: 'POST' })
}

export async function getMonthCsv(month: string): Promise<Blob> {
  const response = await request(`/api/months/${month}/export.csv`)
  return response.blob()
}

export function getConnections(signal?: AbortSignal) {
  return getJson<Connection[]>('/api/connections', { signal })
}

export async function connectFitatu(credentials: { username: string; password: string }) {
  await request('/api/connections/fitatu', { method: 'PUT', body: credentials })
}

export async function connectSuunto(credentials: { token: string }) {
  await request('/api/connections/suunto', { method: 'PUT', body: credentials })
}

export function getHistoryImport(signal?: AbortSignal) {
  return getJson<HistoryImport>('/api/history-import', { signal })
}

/** Starts fetching the whole history, or goes on from where it stopped. */
export async function startHistoryImport() {
  await request('/api/history-import', { method: 'POST' })
}

export async function stopHistoryImport() {
  await request('/api/history-import/stop', { method: 'POST' })
}

export async function disconnect(service: Service) {
  await request(`/api/connections/${service}`, { method: 'DELETE' })
}
