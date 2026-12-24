import { ApiError, getJson, request } from './client'
import type {
  Account,
  Connection,
  DayView,
  HistoryImport,
  MonthView,
  NightCheck,
  NightQuestion,
  Service,
  WatchCheck,
  Weight,
  WeightPreview,
} from './contract'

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

/**
 * The demo names its meals and food in the given language.
 * @param isFollowing Asks only what has come since, without making the server look for newer data once more.
 */
export function getDay(date: string, language: string, isFollowing = false, signal?: AbortSignal) {
  return getJson<DayView>(`/api/days/${date}${isFollowing ? '?following=true' : ''}`, { signal, headers: { 'Accept-Language': language } })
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

/** Lets services that did not answer be asked again right away. */
export async function allowRetry() {
  await request('/api/connections/retry', { method: 'POST' })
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

export async function connectIntervals(credentials: { apiKey: string }) {
  await request('/api/connections/intervals', { method: 'PUT', body: credentials })
}

export async function refreshIntervals() {
  await request('/api/connections/intervals/refresh', { method: 'POST' })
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

export function getNightCheck({ cause, effect }: NightQuestion, signal?: AbortSignal) {
  return getJson<NightCheck>(`/api/checks/nights?cause=${cause}&effect=${effect}`, { signal })
}

export function getWatchCheck(weeks: number, signal?: AbortSignal) {
  return getJson<WatchCheck>(`/api/checks/watch?weeks=${weeks}`, { signal })
}

/** The last year, oldest first. */
export function getWeights(signal?: AbortSignal) {
  return getJson<Weight[]>('/api/weights', { signal })
}

export async function saveWeight({ date, kg }: { date: string; kg: number }) {
  await request(`/api/weights/${date}`, { method: 'PUT', body: { kg } })
}

export async function deleteWeight(date: string) {
  await request(`/api/weights/${date}`, { method: 'DELETE' })
}

/** Only reads the file. Nothing is stored. */
export function previewWeights(file: Blob) {
  return getJson<WeightPreview>('/api/weights/import/preview', { method: 'POST', body: asCsv(file) })
}

export async function importWeights(file: Blob) {
  await request('/api/weights/import', { method: 'POST', body: asCsv(file) })
}

/** Systems disagree about the type of a CSV file, and some give none. */
function asCsv(file: Blob) {
  return new Blob([file], { type: 'text/csv' })
}
