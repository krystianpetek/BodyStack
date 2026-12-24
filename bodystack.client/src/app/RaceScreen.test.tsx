import { QueryClientProvider } from '@tanstack/react-query'
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { I18nextProvider } from 'react-i18next'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import * as api from '../api/bodyStackApi'
import { ApiError } from '../api/client'
import { createMonthHub } from '../api/monthHub'
import { getRacePlan, getRaces, saveRacePlan, type RacePlan } from '../api/races'
import { days } from '../ui/preview/fixtures'
import { racePlan, races } from '../ui/preview/raceAndYearFixtures'
import { stubSystemTheme } from '../ui/test/renderUi'
import { createTexts } from '../ui/texts'
import { App } from './App'
import { createQueryClient } from './queries'

vi.mock('../api/bodyStackApi')
vi.mock('../api/monthHub')
vi.mock(import('../api/races'), { spy: true })

const suggested: RacePlan = { seconds: 10_500, carbohydrateDayBefore: 325, gels: 0, gelGrams: 25 }

/** Works like the real one: an answer says what was saved when the question arrived, however late it is. */
function startServer() {
  const server = {
    saved: null as RacePlan | null,
    /** Set to keep answers or saves on their way until they are let through. */
    answersWait: false,
    savesWait: false,
    answersFail: false,
    waiting: [] as (() => void)[],
    letThrough: () => act(async () => server.waiting.splice(0).forEach(go => go())),
  }
  const wait = (waits: boolean) => (waits ? new Promise<void>(go => server.waiting.push(go)) : Promise.resolve())

  vi.mocked(getRacePlan).mockImplementation(async (_, tried) => {
    if (server.answersFail) throw new ApiError({ code: 'too_many_requests' })
    const plan = { ...(server.saved ?? suggested), ...tried }
    const answer = racePlan({ plan, isSaved: JSON.stringify(plan) === JSON.stringify(server.saved) })
    await wait(server.answersWait)
    return answer
  })
  vi.mocked(saveRacePlan).mockImplementation(async (_, plan) => {
    await wait(server.savesWait)
    server.saved = plan
  })
  return server
}

async function openRace() {
  render(
    <I18nextProvider i18n={createTexts('en')}>
      <QueryClientProvider client={createQueryClient()}>
        <MemoryRouter initialEntries={['/races']}>
          <App />
        </MemoryRouter>
      </QueryClientProvider>
    </I18nextProvider>,
  )
  await screen.findByRole('slider', { name: 'Gels on the way' })
}

const gels = () => screen.getByRole('slider', { name: 'Gels on the way' })
const moveGels = (count: number) => fireEvent.change(gels(), { target: { value: String(count) } })
const save = () => fireEvent.click(screen.getByRole('button', { name: 'Save the plan' }))
const confirmation = () => screen.queryByText('The plan is saved.')
const answerAskedFor = (tried: Partial<RacePlan>) =>
  waitFor(() => expect(getRacePlan).toHaveBeenLastCalledWith('mountains', tried, expect.anything()))

describe('saving a race plan', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(createMonthHub).mockReturnValue({ start: async () => {}, stop: async () => {} })
    localStorage.clear()
    stubSystemTheme(false)
    vi.mocked(api.getAccount).mockResolvedValue({ email: 'ola@example.com', isDemo: false, today: '2026-12-22' })
    vi.mocked(api.getDay).mockImplementation(async date => ({ ...days.deficit, date }))
    vi.mocked(api.getConnections).mockResolvedValue([])
    vi.mocked(getRaces).mockResolvedValue([races.mountains])
  })

  it('is confirmed when an answer from before the save arrives after it', async () => {
    const server = startServer()
    await openRace()

    server.answersWait = true
    server.savesWait = true
    moveGels(2)
    save()
    await answerAskedFor({ gels: 2 })
    const [finishSave, sendOldAnswer] = server.waiting.splice(0)
    server.answersWait = false
    await act(async () => finishSave())
    await act(async () => sendOldAnswer())

    expect(await screen.findByText('The plan is saved.')).toBeInTheDocument()
    expect(gels()).toHaveValue('2')
  })

  it('is confirmed when the answer after it fails', async () => {
    const server = startServer()
    await openRace()
    moveGels(2)
    await answerAskedFor({ gels: 2 })

    server.answersFail = true
    save()

    expect(await screen.findByText('The plan is saved.')).toBeInTheDocument()
  })

  it('keeps a change made during a save, and sends the next save only after it', async () => {
    const server = startServer()
    await openRace()

    server.savesWait = true
    moveGels(2)
    save()
    await waitFor(() => expect(saveRacePlan).toHaveBeenCalledOnce())
    moveGels(3)
    save()
    await answerAskedFor({ gels: 3 })
    expect(saveRacePlan).toHaveBeenCalledOnce()

    await server.letThrough()
    await waitFor(() => expect(saveRacePlan).toHaveBeenCalledTimes(2))
    expect(gels()).toHaveValue('3')
    expect(confirmation()).not.toBeInTheDocument()

    await server.letThrough()
    expect(await screen.findByText('The plan is saved.')).toBeInTheDocument()
    expect(server.saved?.gels).toBe(3)
  })

  it('does not call an earlier plan saved after another one was', async () => {
    const server = startServer()
    await openRace()
    for (const count of [2, 3]) {
      moveGels(count)
      await answerAskedFor({ gels: count })
      save()
      await screen.findByText('The plan is saved.')
    }

    server.answersWait = true
    moveGels(2)
    await answerAskedFor({ gels: 2 })

    expect(confirmation()).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save the plan' })).toBeInTheDocument()
  })

  it('shows the saved plan, and not the one before it, when the page is opened again', async () => {
    startServer()
    await openRace()
    const gelSize = () => screen.findByLabelText('Carbohydrate in one gel, in grams')
    fireEvent.change(await gelSize(), { target: { value: '30' } })
    await answerAskedFor({ gelGrams: 30 })
    save()
    await screen.findByText('The plan is saved.')

    fireEvent.click(screen.getByRole('link', { name: 'Day' }))
    await screen.findByRole('heading', { name: 'Tuesday 22 December' })
    fireEvent.click(screen.getByRole('link', { name: 'Race' }))

    expect(await gelSize()).toHaveValue('30')
    expect(await screen.findByText('The plan is saved.')).toBeInTheDocument()
  })
})
