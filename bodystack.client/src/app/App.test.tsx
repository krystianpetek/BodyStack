import { QueryClientProvider } from '@tanstack/react-query'
import { act, cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { I18nextProvider } from 'react-i18next'
import { MemoryRouter, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import * as api from '../api/bodyStackApi'
import { ApiError } from '../api/client'
import type { Account, DayView } from '../api/contract'
import { createMonthHub } from '../api/monthHub'
import { getRacePlan, getRaces } from '../api/races'
import { getYear } from '../api/year'
import { nightChecks, watchChecks, weightPreview, weights } from '../ui/preview/checkFixtures'
import { days, historyImports, months } from '../ui/preview/fixtures'
import { racePlans, races, years } from '../ui/preview/raceAndYearFixtures'
import { stubSystemTheme } from '../ui/test/renderUi'
import { createTexts } from '../ui/texts'
import { App } from './App'
import { createQueryClient } from './queries'

vi.mock('../api/bodyStackApi')
vi.mock('../api/monthHub')
vi.mock(import('../api/races'), { spy: true })
vi.mock(import('../api/year'), { spy: true })

const person: Account = { email: 'ola@example.com', isDemo: false, today: '2026-12-22' }
const demo: Account = { email: 'demo@example.com', isDemo: true, today: '2026-12-22' }

function Address() {
  const { pathname, search } = useLocation()
  return <output data-testid="address">{pathname + search}</output>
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
    vi.mocked(api.getHistoryImport).mockResolvedValue(historyImports.none)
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
    openApp('/days/2025-12-01')

    expect(await screen.findByRole('link', { name: 'Previous day' })).toHaveAttribute('aria-disabled', 'true')
  })

  it.each(['/days/2025-11-30', '/months/2025-11'])('says that the demo starts after %s', async old => {
    vi.mocked(api.getAccount).mockResolvedValue(demo)
    openApp(old)

    expect(await screen.findByRole('heading', { name: 'The sample data starts later' })).toBeInTheDocument()
    expect(screen.getByText(/1 December 2025/)).toBeInTheDocument()
  })

  describe('the note about sample data', () => {
    const addresses = [
      ...['/days', '/days/2026-12-20', '/days/2026-12-20?number=burned', '/months', '/years', '/races'],
      ...['/check/nap/hrv', '/check/watch', '/nothing/here'],
    ]

    beforeEach(() => {
      vi.mocked(api.getNightCheck).mockResolvedValue(nightChecks.lowerHrv)
      vi.mocked(api.getWatchCheck).mockResolvedValue(watchChecks.tooMuch)
      vi.mocked(api.getWeights).mockResolvedValue(weights)
      vi.mocked(getYear).mockResolvedValue(years.lastMonths)
      vi.mocked(getRaces).mockResolvedValue([races.mountains])
      vi.mocked(getRacePlan).mockResolvedValue(racePlans.runsLow)
    })

    it.each(addresses)('is at the bottom of %s in the demo, and only there', async address => {
      vi.mocked(api.getAccount).mockResolvedValue(demo)
      openApp(address)
      await screen.findByRole('heading', { level: 1 })
      await settle()

      expect(screen.getAllByText(/sample data|demo/i, { selector: 'p, h1, h2, h3' })).toHaveLength(1)
      const bottom = within(screen.getByRole('contentinfo'))
      expect(bottom.getByText(/You are viewing sample data\./)).toBeInTheDocument()
      expect(bottom.getByRole('button', { name: 'Leave the demo' })).toBeInTheDocument()
    })

    it.each([...addresses, '/', '/connections', '/races/new'])('is not on %s of an ordinary account', async address => {
      openApp(address)
      await screen.findByRole('heading', { level: 1 })
      await settle()

      expect(document.body).not.toHaveTextContent(/demo|sample/i)
    })

    it('is not on the sign-in page, which does not lead to the demo either', async () => {
      for (const account of [null, demo]) {
        vi.mocked(api.getAccount).mockResolvedValue(account)
        openApp('/sign-in')
        expect(await screen.findByLabelText('Email')).toBeInTheDocument()
        await settle()

        expect(document.body).not.toHaveTextContent(/demo|sample/i)
        cleanup()
      }
    })

    /** Lets the answers arrive, so the whole page is there. */
    const settle = () => act(() => new Promise(resolve => setTimeout(resolve, 20)))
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

  describe('checking', () => {
    beforeEach(() => {
      vi.mocked(api.getNightCheck).mockImplementation(async question => ({ ...nightChecks.lowerHrv, ...question }))
      vi.mocked(api.getWatchCheck).mockResolvedValue(watchChecks.tooMuch)
      vi.mocked(api.getWeights).mockResolvedValue(weights)
    })

    it('gives every question an address', async () => {
      openApp('/check')
      expect(await screen.findByText(/HRV at night was/)).toBeInTheDocument()
      expect(address()).toBe('/check/deficit/hrv')

      fireEvent.change(screen.getByLabelText('What to check'), { target: { value: 'lateWorkout' } })

      expect(await screen.findByText(/After a workout that ended past 19:00, HRV/)).toBeInTheDocument()
      expect(address()).toBe('/check/late-workout/hrv')
    })

    it.each(['/check/moon/hrv', '/check/nap/mood', '/check/watch/5'])('has no page at %s', async wrong => {
      openApp(wrong)

      expect(await screen.findByRole('heading', { name: 'There is no such page' })).toBeInTheDocument()
    })

    it('works the watch out again after a weight was saved', async () => {
      openApp('/check/watch')
      fireEvent.change(await screen.findByLabelText('Weight in kg'), { target: { value: '73.4' } })
      const before = vi.mocked(api.getWatchCheck).mock.calls.length

      fireEvent.click(screen.getByRole('button', { name: 'Save weight' }))

      expect(await screen.findByText(/^Saved 73\.40/)).toBeInTheDocument()
      expect(api.saveWeight).toHaveBeenCalledWith({ date: '2026-12-22', kg: 73.4 })
      await vi.waitFor(() => expect(vi.mocked(api.getWatchCheck).mock.calls.length).toBeGreaterThan(before))
      expect(address()).toBe('/check/watch/12')
    })

    it('stores a file only after it was shown', async () => {
      vi.mocked(api.previewWeights).mockResolvedValue(weightPreview)
      openApp('/check/watch')
      const file = new File(['2026-12-01;74'], 'weights.csv')

      fireEvent.change(await screen.findByLabelText('Choose a CSV file'), { target: { files: [file] } })
      const save = await screen.findByRole('button', { name: 'Save these weigh-ins' })
      expect(api.importWeights).not.toHaveBeenCalled()
      fireEvent.click(save)

      expect(await screen.findByText('Weigh-ins saved from the file: 212.')).toBeInTheDocument()
      expect(api.importWeights).toHaveBeenCalledWith(file)
    })

    it('does not send a file that is too large', async () => {
      openApp('/check/watch')
      const file = new File(['x'.repeat(256 * 1024 + 1)], 'weights.csv')

      fireEvent.change(await screen.findByLabelText('Choose a CSV file'), { target: { files: [file] } })

      expect(await screen.findByText('This file is too large')).toBeInTheDocument()
      expect(api.previewWeights).not.toHaveBeenCalled()
    })

    it('keeps the weights within reach when the watch cannot be judged', async () => {
      vi.mocked(api.getWatchCheck).mockRejectedValue(new ApiError({ code: 'connection_missing' }))
      openApp('/check/watch')

      expect(await screen.findByText('A connection is missing')).toBeInTheDocument()
      expect(await screen.findByLabelText('Weight in kg')).toBeInTheDocument()
    })
  })

  describe('newer data', () => {
    const hub = () => vi.mocked(createMonthHub).mock.lastCall![0] as Required<Parameters<typeof createMonthHub>[0]>
    const date = '2026-12-21'

    it('replaces what was stored as soon as it comes, and the line goes away', async () => {
      vi.mocked(api.getDay).mockResolvedValue(days.waitingForWatch)
      openApp(`/days/${date}`)
      expect(await screen.findByText('Checking for new data')).toBeInTheDocument()
      expect(await screen.findByText('Getting the watch data…')).toBeInTheDocument()

      vi.mocked(api.getDay).mockResolvedValue(days.deficit)
      act(() => hub().onFetched({ source: 'watch', date: null }))

      expect(await screen.findByText('670 kcal deficit')).toBeInTheDocument()
      expect(screen.queryByText('Checking for new data')).not.toBeInTheDocument()
      expect(vi.mocked(api.getDay).mock.lastCall!.slice(0, 3)).toEqual([date, 'en', true])
    })

    it('from intervals.icu shows up on the open page', async () => {
      vi.mocked(api.getDay).mockResolvedValue({ ...days.withoutMeals, updates: { checking: ['intervals'], failed: [], expired: [] } })
      openApp(`/days/${date}`)
      await screen.findByText('Checking for new data')

      vi.mocked(api.getDay).mockResolvedValue(days.eatenElsewhere)
      act(() => hub().onFetched({ source: 'intervals', date: null }))

      expect(await screen.findByText(/The eaten calories come from intervals\.icu/)).toBeInTheDocument()
    })

    it('of another day does not touch the open one', async () => {
      vi.mocked(api.getDay).mockResolvedValue(days.waitingForMeals)
      openApp(`/days/${date}`)
      await screen.findByText('Getting the meals…')
      // The connection has just been made, and asks once for what it may have missed.
      await act(() => new Promise(resolve => setTimeout(resolve, 20)))
      const before = vi.mocked(api.getDay).mock.calls.length

      act(() => hub().onFetched({ source: 'meals', date: '2026-12-20' }))
      await act(() => new Promise(resolve => setTimeout(resolve, 20)))

      expect(vi.mocked(api.getDay).mock.calls.length).toBe(before)
    })

    it('that comes after moving on does not land on the next day', async () => {
      let answerLate: (day: DayView) => void = () => {}
      vi.mocked(api.getDay).mockImplementation(asked =>
        asked === date ? new Promise(resolve => (answerLate = resolve)) : Promise.resolve({ ...days.surplus, date: asked }),
      )
      openApp(`/days/${date}`)
      fireEvent.click(await screen.findByRole('link', { name: 'Previous day' }))
      expect(await screen.findByText('330 kcal surplus')).toBeInTheDocument()

      await act(async () => answerLate(days.deficit))

      expect(screen.getByRole('heading', { name: 'Sunday 20 December' })).toBeInTheDocument()
      expect(screen.getByText('330 kcal surplus')).toBeInTheDocument()
    })

    it('can be asked for again after a failure', async () => {
      vi.mocked(api.getDay).mockResolvedValue(days.watchFailed)
      openApp(`/days/${date}`)
      const again = await screen.findByRole('button', { name: 'Try again' })

      vi.mocked(api.getDay).mockResolvedValue(days.deficit)
      fireEvent.click(again)

      expect(await screen.findByText('670 kcal deficit')).toBeInTheDocument()
      expect(api.allowRetry).toHaveBeenCalledOnce()
    })

    it('is not promised in the demo', async () => {
      vi.mocked(api.getAccount).mockResolvedValue(demo)
      openApp(`/days/${date}`)

      expect(await screen.findByText('670 kcal deficit')).toBeInTheDocument()
      expect(createMonthHub).not.toHaveBeenCalled()
    })
  })

  describe('recalculating', () => {
    const hub = () => vi.mocked(createMonthHub).mock.lastCall![0] as Required<Parameters<typeof createMonthHub>[0]>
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

  describe('explaining a number', () => {
    it('opens from the number and gives the focus back on closing', async () => {
      openApp('/days/2026-12-21')

      fireEvent.click(await screen.findByRole('link', { name: /^3,310\s?kcal/ }))
      expect(address()).toBe('/days/2026-12-21?number=burned')
      expect(screen.getByRole('heading', { level: 2 })).toHaveFocus()
      expect(document.title).toContain('Burned, Monday 21 December')

      fireEvent.click(screen.getByRole('link', { name: 'The whole day' }))
      expect(address()).toBe('/days/2026-12-21')
      expect(screen.getByRole('link', { name: /^3,310\s?kcal/ })).toHaveFocus()
    })

    it('stays open while moving between days', async () => {
      openApp('/days/2026-12-20?number=eaten')

      fireEvent.click(await screen.findByRole('link', { name: 'Next day' }))

      expect(address()).toBe('/days/2026-12-21?number=eaten')
    })

    it('stays open when the address names today', async () => {
      openApp('/days/2026-12-22?number=eaten')

      expect(await screen.findByRole('heading', { name: /The products from Fitatu add up to/ })).toBeInTheDocument()
      expect(address()).toBe('/days?number=eaten')
    })

    it('shows the day when the address names something else', async () => {
      openApp('/days/2026-12-21?number=steps')

      expect(await screen.findByRole('link', { name: /^3,310\s?kcal/ })).toBeInTheDocument()
    })
  })

  describe('fetching the whole history', () => {
    const hub = () => vi.mocked(createMonthHub).mock.lastCall![0] as Required<Parameters<typeof createMonthHub>[0]>

    it('starts and follows it live', async () => {
      vi.mocked(api.getConnections).mockResolvedValue([{ service: 'suunto', status: 'connected' }])
      openApp('/connections')
      const start = await screen.findByRole('button', { name: 'Fetch the whole history' })

      vi.mocked(api.getHistoryImport).mockResolvedValue(historyImports.running)
      fireEvent.click(start)
      expect(await screen.findByText('Days of this month: 12 of 31')).toBeInTheDocument()
      expect(api.startHistoryImport).toHaveBeenCalledOnce()

      act(() => hub().onHistoryProgress({ ...historyImports.running, daysDone: 13 }))
      expect(await screen.findByText('Days of this month: 13 of 31')).toBeInTheDocument()

      act(() => hub().onHistoryProgress(historyImports.finished))
      expect(await screen.findByText('The whole history has been fetched.')).toBeInTheDocument()
    })

    it('says why it did not start', async () => {
      vi.mocked(api.getConnections).mockResolvedValue([{ service: 'suunto', status: 'connected' }])
      vi.mocked(api.startHistoryImport).mockRejectedValue(new ApiError({ code: 'connection_expired' }))
      openApp('/connections')

      fireEvent.click(await screen.findByRole('button', { name: 'Fetch the whole history' }))

      expect(await screen.findByText('A connection has expired')).toBeInTheDocument()
    })
  })
})
