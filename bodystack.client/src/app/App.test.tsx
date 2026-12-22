import { QueryClientProvider } from '@tanstack/react-query'
import { act, fireEvent, render, screen } from '@testing-library/react'
import { I18nextProvider } from 'react-i18next'
import { MemoryRouter, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import * as api from '../api/bodyStackApi'
import { ApiError } from '../api/client'
import type { Account } from '../api/contract'
import { createMonthHub } from '../api/monthHub'
import { days, months } from '../ui/preview/fixtures'
import { stubSystemTheme } from '../ui/test/renderUi'
import { createTexts } from '../ui/texts'
import { App } from './App'
import { createQueryClient } from './queries'

vi.mock('../api/bodyStackApi')
vi.mock('../api/monthHub')

const person: Account = { email: 'ola@example.com', isDemo: false, today: '2026-12-22' }
const demo: Account = { email: 'demo@example.com', isDemo: true, today: '2026-12-22' }

function Address() {
  return <output data-testid="address">{useLocation().pathname}</output>
}

function openApp(address: string) {
  render(
    <I18nextProvider i18n={createTexts('en')}>
      <QueryClientProvider client={createQueryClient()}>
        <MemoryRouter initialEntries={[address]}>
          <App />
          <Address />
        </MemoryRouter>
      </QueryClientProvider>
    </I18nextProvider>,
  )
}

const address = () => screen.getByTestId('address').textContent

describe('App', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    localStorage.clear()
    stubSystemTheme(false)
    vi.mocked(api.getAccount).mockResolvedValue(person)
    vi.mocked(api.getDay).mockImplementation(async date => ({ ...days.deficit, date }))
    vi.mocked(api.getMonth).mockResolvedValue(months.usual)
    vi.mocked(api.getConnections).mockResolvedValue([])
    vi.mocked(createMonthHub).mockReturnValue({ start: async () => {}, stop: async () => {} })
  })

  it('asks for sign-in and then goes back to the page that was open', async () => {
    vi.mocked(api.getAccount).mockResolvedValueOnce(null)
    openApp('/days/2026-12-20')

    fireEvent.change(await screen.findByLabelText('Email'), { target: { value: person.email } })
    fireEvent.change(screen.getByLabelText('Password'), { target: { value: 'made-up' } })
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('heading', { name: 'Sunday 20 December' })).toBeInTheDocument()
    expect(address()).toBe('/days/2026-12-20')
  })

  it('sends a person whose session has ended to sign-in', async () => {
    vi.mocked(api.getDay).mockRejectedValue(new ApiError({ code: 'not_signed_in' }))
    openApp('/days/2026-12-20')

    expect(await screen.findByText('Sign in to go back to the page you had open.')).toBeInTheDocument()
  })

  it('moves an app left open overnight on to the new day', async () => {
    openApp('/days')
    expect(await screen.findByRole('heading', { name: 'Tuesday 22 December' })).toBeInTheDocument()

    vi.mocked(api.getAccount).mockResolvedValue({ ...person, today: '2026-12-23' })
    act(() => void document.dispatchEvent(new Event('visibilitychange', { bubbles: true })))

    expect(await screen.findByRole('heading', { name: 'Wednesday 23 December' })).toBeInTheDocument()
  })

  it('offers people their own day instead of the demo', async () => {
    openApp('/')

    expect(await screen.findByRole('link', { name: 'Go to your day' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Open the demo' })).not.toBeInTheDocument()
  })

  it('does not sign a person out of their own account by opening the demo', async () => {
    vi.mocked(api.getAccount).mockResolvedValueOnce(null)
    openApp('/')

    fireEvent.click(await screen.findByRole('button', { name: 'Open the demo' }))

    await screen.findByRole('heading', { name: 'Tuesday 22 December' })
    expect(api.openDemo).not.toHaveBeenCalled()
  })

  it('keeps the demo within its months', async () => {
    vi.mocked(api.getAccount).mockResolvedValue(demo)
    openApp('/days/2026-09-01')

    expect(await screen.findByRole('link', { name: 'Previous day' })).toHaveAttribute('aria-disabled', 'true')
  })

  it.each(['/days/2026-08-31', '/months/2026-08'])('says that the demo starts after %s', async old => {
    vi.mocked(api.getAccount).mockResolvedValue(demo)
    openApp(old)

    expect(await screen.findByRole('heading', { name: 'The demo starts later' })).toBeInTheDocument()
    expect(screen.getByText(/1 September 2026/)).toBeInTheDocument()
  })

  it('hides connections in the demo', async () => {
    vi.mocked(api.getAccount).mockResolvedValue(demo)
    openApp('/connections')

    expect(await screen.findByRole('heading', { name: 'Tuesday 22 December' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Connections' })).not.toBeInTheDocument()
  })

  it.each(['/days/2026-02-30', '/months/2026-13', '/nothing/here'])('has no page at %s', async wrong => {
    openApp(wrong)

    expect(await screen.findByRole('heading', { name: 'There is no such page' })).toBeInTheDocument()
  })

  describe('recalculating', () => {
    const hub = () => vi.mocked(createMonthHub).mock.lastCall![0]
    const month = '2026-12'

    async function startRecalculating() {
      openApp('/months')
      fireEvent.click(await screen.findByRole('button', { name: 'Recalculate month' }))
      await vi.waitFor(() => expect(api.recalculateMonth).toHaveBeenCalledWith(month))
    }

    it('follows the progress until the month is ready', async () => {
      await startRecalculating()

      act(() => hub().onProgress({ month, done: 0, total: 2, error: null }))
      act(() => hub().onDayReady('2026-12-01'))
      act(() => hub().onProgress({ month, done: 1, total: 2, error: null }))
      expect(screen.getByRole('progressbar', { name: 'Days recalculated: 1 of 2' })).toBeInTheDocument()

      act(() => hub().onDayReady('2026-12-02'))
      act(() => hub().onProgress({ month, done: 2, total: 2, error: null }))
      expect(screen.getByText('The month is up to date.')).toBeInTheDocument()
    })

    it('says when some days could not be fetched', async () => {
      await startRecalculating()

      act(() => hub().onProgress({ month, done: 0, total: 2, error: null }))
      act(() => hub().onDayReady('2026-12-01'))
      act(() => hub().onProgress({ month, done: 2, total: 2, error: null }))

      expect(screen.getByRole('alert')).toHaveTextContent('Some days could not be recalculated')
    })

    it('explains a limit and how long to wait', async () => {
      vi.mocked(api.recalculateMonth).mockRejectedValue(
        new ApiError({ code: 'recalculation_limit', retryAfterSeconds: 90 }),
      )
      await startRecalculating()

      expect(await screen.findByRole('alert')).toHaveTextContent('You can try again in 2 min.')
    })
  })
})
