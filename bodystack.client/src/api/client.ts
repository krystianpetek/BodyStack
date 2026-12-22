import type { Problem } from './contract'

/** A request that failed, with a stable code the UI can explain. */
export class ApiError extends Error {
  readonly problem: Problem

  constructor(problem: Problem) {
    super(problem.code)
    this.problem = problem
  }
}

export function problemOf(error: unknown): Problem {
  return error instanceof ApiError ? error.problem : { code: 'unknown' }
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: unknown
  headers?: Record<string, string>
  signal?: AbortSignal
}

export async function request(path: string, options: RequestOptions = {}): Promise<Response> {
  const response = await send(path, options)
  if (response.ok) return response

  const problem = await readProblem(response)
  if (problem.code !== 'invalid_csrf_token') throw new ApiError(problem)

  // Signing in or out in another tab replaces the token. Asking for the account brings the current one.
  await send('/api/account')
  const secondResponse = await send(path, options)
  if (secondResponse.ok) return secondResponse
  throw new ApiError(await readProblem(secondResponse))
}

export async function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await request(path, { signal })
  return (await response.json()) as T
}

async function send(path: string, { method = 'GET', body, headers, signal }: RequestOptions = {}) {
  try {
    return await fetch(path, {
      method,
      signal,
      body: body === undefined ? undefined : JSON.stringify(body),
      headers: {
        // The demo names its food in this language.
        'Accept-Language': document.documentElement.lang,
        ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
        ...(method === 'GET' ? {} : { 'X-XSRF-TOKEN': readCookie('XSRF-TOKEN') }),
        ...headers,
      },
    })
  } catch (error) {
    if (signal?.aborted) throw error
    throw new ApiError({ code: 'network_error' })
  }
}

async function readProblem(response: Response): Promise<Problem> {
  const body = (await response.json().catch(() => null)) as Partial<Problem> | null
  if (body?.code) return { code: body.code, missingDays: body.missingDays }
  if (response.status === 401) return { code: 'not_signed_in' }
  if (response.status === 429) return { code: 'too_many_attempts' }
  return { code: 'unknown' }
}

function readCookie(name: string): string {
  const cookie = document.cookie.split('; ').find(entry => entry.startsWith(`${name}=`))
  return cookie ? decodeURIComponent(cookie.slice(name.length + 1)) : ''
}
