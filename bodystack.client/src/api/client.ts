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
  /** A blob is sent as it is, with its own content type. Anything else is sent as JSON. */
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

export async function getJson<T>(path: string, options?: RequestOptions): Promise<T> {
  const response = await request(path, options)
  return (await response.json()) as T
}

async function send(path: string, { method = 'GET', body, headers, signal }: RequestOptions = {}) {
  try {
    return await fetch(path, {
      method,
      signal,
      body: body === undefined || body instanceof Blob ? body : JSON.stringify(body),
      headers: {
        // A file brings its own type.
        ...(body === undefined || body instanceof Blob ? {} : { 'Content-Type': 'application/json' }),
        ...(method === 'GET' ? {} : { 'X-XSRF-TOKEN': readCookie('XSRF-TOKEN') }),
        ...headers,
      },
    })
  } catch (error) {
    if (signal?.aborted) throw error
    throw new ApiError({ code: 'network_error' })
  }
}

/** For the answers that come without a code of their own. */
const codesByStatus: Record<number, string> = { 
  401: 'not_signed_in',
  413: 'file_too_large',
  429: 'too_many_requests',
}

async function readProblem(response: Response): Promise<Problem> {
  const body = (await response.json().catch(() => null)) as Partial<Problem> | null
  return {
    code: body?.code ?? codesByStatus[response.status] ?? 'unknown',
    missingDays: body?.missingDays,
    retryAfterSeconds: Number(response.headers.get('Retry-After')) || undefined,
  }
}

function readCookie(name: string): string {
  const cookie = document.cookie.split('; ').find(entry => entry.startsWith(`${name}=`))
  return cookie ? decodeURIComponent(cookie.slice(name.length + 1)) : ''
}
