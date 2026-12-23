import { fireEvent, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { Race, RacePlan, RacePlanView } from '../../api/races'
import { racePlans, races } from '../preview/raceAndYearFixtures'
import { parseNumber } from '../shared/parseNumber'
import { renderUi } from '../test/renderUi'
import { kilometerMarks, profileArea, raceChart } from './chartLines'
import { NewRacePage } from './NewRacePage'
import { RacePage } from './RacePage'

const idle = { isSending: false, problem: null }

function renderRace(
  view: RacePlanView,
  { isDemo = false, tried = {}, race = races.mountains as Race }: { isDemo?: boolean; tried?: Partial<RacePlan>; race?: Race } = {},
) {
  const actions = { onTry: vi.fn(), onChoose: vi.fn(), onSave: vi.fn(), onDelete: vi.fn(), onWeigh: vi.fn() }
  renderUi(
    <RacePage
      races={[races.withoutFile, races.mountains]}
      race={race}
      today="2026-12-22"
      isDemo={isDemo}
      view={{ status: 'ready', data: view }}
      tried={tried}
      saving={idle}
      deleting={idle}
      weighing={idle}
      {...actions}
    />,
  )
  return actions
}

describe('RacePage', () => {
  it('tries out what the sliders say', () => {
    const { onTry } = renderRace(racePlans.runsLow)

    const time = screen.getByRole('slider', { name: 'Czas na mecie' })
    expect(time).toHaveAttribute('aria-valuetext', '2\u00a0h\u00a055\u00a0min')
    fireEvent.change(time, { target: { value: '10800' } })
    fireEvent.change(screen.getByRole('slider', { name: 'Żele na trasie' }), { target: { value: '3' } })

    expect(onTry.mock.calls).toEqual([[{ seconds: 10_800 }], [{ gels: 3 }]])
  })

  it('takes only sensible gels', () => {
    const { onTry } = renderRace(racePlans.runsLow)
    const size = screen.getByRole('textbox', { name: /w jednym żelu/ })

    fireEvent.change(size, { target: { value: '400' } })
    expect(size).toBeInvalid()
    expect(onTry).not.toHaveBeenCalled()

    fireEvent.change(size, { target: { value: '40' } })
    expect(onTry).toHaveBeenCalledWith({ gelGrams: 40 })
  })

  it('saves the plan as it is on the sliders', () => {
    const { onSave } = renderRace(racePlans.lasts, { tried: { gels: 2 } })

    expect(screen.queryByText('Plan jest zapisany.')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Zapisz plan' }))

    expect(onSave).toHaveBeenCalledWith({ ...racePlans.lasts.plan, gels: 2 })
  })

  it('says when the plan is saved', () => {
    renderRace(racePlans.lasts)

    expect(screen.getByText('Plan jest zapisany.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Zapisz plan' })).not.toBeInTheDocument()
  })

  it('offers nothing in the demo that would change it', () => {
    renderRace(racePlans.runsLow, { isDemo: true })

    expect(screen.getByRole('button', { name: 'Zapisz plan' })).toBeDisabled()
    expect(screen.getByText('Przykładowego planu nie można zapisać.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Usuń/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Dodaj bieg' })).not.toBeInTheDocument()
  })

  it('says how many runs the model is fitted to, and that it is an estimate', () => {
    renderRace(racePlans.runsLow)
    expect(screen.getByText(/dopasowana do Twoich biegów.*Ich liczba: 161/)).toBeInTheDocument()
    expect(screen.getByText(/nie porada medyczna/)).toBeInTheDocument()
  })

  it('says plainly when there are too few runs', () => {
    renderRace(racePlans.fewRuns)
    expect(screen.getByText(/Na razie jest ich: 2/)).toBeInTheDocument()
    expect(screen.getByText(/Masz za mało biegów/)).toBeInTheDocument()
    expect(screen.getByText('Wydolność typowa, nie zmierzona')).toBeInTheDocument()
  })

  it('asks for the weight instead of inventing one', () => {
    const { onWeigh } = renderRace(racePlans.noWeight)
    expect(screen.queryByRole('img')).not.toBeInTheDocument()

    const field = screen.getByRole('textbox', { name: 'Waga w kilogramach' })
    fireEvent.click(screen.getByRole('button', { name: 'Zapisz i policz' }))
    expect(field).toBeInvalid()
    expect(onWeigh).not.toHaveBeenCalled()

    fireEvent.change(field, { target: { value: '71,5' } })
    fireEvent.click(screen.getByRole('button', { name: 'Zapisz i policz' }))
    expect(onWeigh).toHaveBeenCalledWith(71.5)
  })

  it('asks before it deletes', () => {
    const { onDelete } = renderRace(racePlans.runsLow)

    fireEvent.click(screen.getByRole('button', { name: 'Usuń bieg' }))
    expect(onDelete).not.toHaveBeenCalled()
    expect(screen.getByText(/Usunąć „Półmaraton górski”/)).toHaveFocus()

    fireEvent.click(screen.getByRole('button', { name: 'Tak, usuń' }))
    expect(onDelete).toHaveBeenCalledOnce()
  })
})

describe('NewRacePage', () => {
  function renderForm(changes: Partial<Parameters<typeof NewRacePage>[0]> = {}) {
    const onAdd = vi.fn()
    const onRead = vi.fn()
    renderUi(<NewRacePage adding={idle} onAdd={onAdd} route={null} reading={idle} onRead={onRead} {...changes} />)
    return { onAdd, onRead }
  }

  const fill = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } })
  const submit = () => fireEvent.click(screen.getByRole('button', { name: 'Dodaj bieg' }))

  it('says that the way of the route is not kept', () => {
    renderForm()
    expect(screen.getByLabelText('Plik GPX')).toHaveAccessibleDescription(/nie zapisuje, którędy biegnie trasa/)
  })

  it('adds a race with a typed distance', () => {
    const { onAdd } = renderForm()
    fill('Nazwa', ' Bieg ')
    fill('Data', '2027-03-01')
    fireEvent.click(screen.getByRole('button', { name: 'Wpisana ręcznie' }))
    fill('Dystans w kilometrach', '900')
    fill('Suma podejść w metrach', '120')

    submit()
    expect(screen.getByLabelText('Dystans w kilometrach')).toHaveFocus()
    expect(onAdd).not.toHaveBeenCalled()

    fill('Dystans w kilometrach', '10,5')
    submit()
    expect(onAdd).toHaveBeenCalledWith({ name: 'Bieg', date: '2027-03-01', distanceMeters: 10_500, ascentMeters: 120 })
  })

  it('adds a race with the profile from a file', () => {
    const route = { distanceMeters: 5000, ascentMeters: 40, descentMeters: 38, heights: [100, 140, 102] }
    const { onAdd } = renderForm({ route })
    fill('Nazwa', 'Bieg')
    fill('Data', '2027-03-01')

    expect(screen.getByRole('img', { name: 'Profil odczytanej trasy' })).toBeInTheDocument()
    submit()
    expect(onAdd).toHaveBeenCalledWith({ name: 'Bieg', date: '2027-03-01', distanceMeters: 5000, heights: route.heights })
  })

  it('needs a file or numbers', () => {
    const { onAdd } = renderForm()
    fill('Nazwa', 'Bieg')
    fill('Data', '2027-03-01')
    submit()
    expect(screen.getByText('Wybierz plik GPX.')).toBeInTheDocument()
    expect(onAdd).not.toHaveBeenCalled()
  })
})

describe('the chart', () => {
  it('turns red where the store runs low', () => {
    const chart = raceChart(racePlans.runsLow.estimate!, 21.1, true)
    expect(chart.lowLeft).toBeCloseTo(91.94)
    expect(chart.low).toMatch(/^M92 /)
    expect(raceChart(racePlans.lasts.estimate!, 21.1, true).low).toBeNull()
  })

  it('keeps everything inside the picture', () => {
    const heights = [...profileArea([500, 900, 480], 68, 100).matchAll(/ ([\d.]+)/g)].map(match => Number(match[1]))
    expect(Math.min(...heights)).toBeGreaterThanOrEqual(68)
    expect(Math.max(...heights)).toBeLessThanOrEqual(100)
  })

  it('has few enough marks for a phone', () => {
    expect(kilometerMarks(21.1)).toEqual([0, 5, 10, 15, 20])
    expect(kilometerMarks(1.2)).toEqual([0, 1])
    expect(kilometerMarks(200)).toEqual([0, 50, 100, 150, 200])
  })
})

describe('parseNumber', () => {
  it.each([
    ['21,1', 21.1],
    ['21.1', 21.1],
    ['1 200', 1200],
    ['', null],
    ['-5', null],
    ['1e3', null],
    ['12abc', null],
    ['5000', null],
  ])('reads "%s"', (text, value) => expect(parseNumber(text, 0, 2000)).toBe(value))
})
