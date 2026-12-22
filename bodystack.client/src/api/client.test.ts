import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccount, getDay, signIn, signOut } from './bodyStackApi'
import { problemOf } from './client'

const fetchMock = vi.fn<typeof fetch>()

function answer(status: number, body?: unknown, headers?: Record<string, string>) {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers })
}

function problem(promise: Promise<unknown>) {
  return promise.then(() => null, problemOf)
}

function headersOfCall(index: number) {
  return new Headers(fetchMock.mock.calls[index][1]?.headers)
}

describe('the API client', () => {
  beforeEach(() => {
    vi.stubGlobal('fetch', fetchMock)
    document.cookie = 'XSRF-TOKEN=first'
  })

  afterEach(() => {
    fetchMock.mockReset()
    vi.unstubAllGlobals()
  })

  it('sends the CSRF token with changes only', async () => {
    fetchMock.mockResolvedValueOnce(answer(200, {})).mockResolvedValueOnce(answer(204))

    await getDay('2026-12-21', 'en')
    await signOut()

    expect(headersOfCall(0).has('X-XSRF-TOKEN')).toBe(false)
    expect(headersOfCall(0).get('Accept-Language')).toBe('en')
    expect(headersOfCall(1).get('X-XSRF-TOKEN')).toBe('first')
  })

  it('gets a new CSRF token and tries once more when the old one is refused', async () => {
    fetchMock
      .mockResolvedValueOnce(answer(400, { code: 'invalid_csrf_token' }))
      .mockImplementationOnce(async () => {
        document.cookie = 'XSRF-TOKEN=second'
        return answer(200, {})
      })
      .mockResolvedValueOnce(answer(204))

    await signOut()

    expect(fetchMock.mock.calls.map(([path]) => path)).toEqual([
      '/api/account/sign-out',
      '/api/account',
      '/api/account/sign-out',
    ])
    expect(headersOfCall(2).get('X-XSRF-TOKEN')).toBe('second')
  })

  it('returns no account when nobody is signed in', async () => {
    fetchMock.mockResolvedValueOnce(answer(401))

    expect(await getAccount()).toBeNull()
  })

  it('tells a wrong password from an ended session', async () => {
    fetchMock.mockResolvedValueOnce(answer(401)).mockResolvedValueOnce(answer(401))

    expect(await problem(signIn({ email: 'ola@example.com', password: 'made-up' }))).toMatchObject({
      code: 'invalid_credentials',
    })
    expect(await problem(getDay('2026-12-21', 'pl'))).toMatchObject({ code: 'not_signed_in' })
  })

  it('passes on how long to wait', async () => {
    fetchMock.mockResolvedValueOnce(answer(429, { code: 'demo_busy' }, { 'Retry-After': '12' }))

    expect(await problem(signOut())).toMatchObject({ code: 'demo_busy', retryAfterSeconds: 12 })
  })

  it('explains that the server cannot be reached', async () => {
    fetchMock.mockRejectedValueOnce(new TypeError('Failed to fetch'))

    expect(await problem(signOut())).toEqual({ code: 'network_error' })
  })
})
