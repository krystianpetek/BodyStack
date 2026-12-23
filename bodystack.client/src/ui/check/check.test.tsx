import { fireEvent, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { NightCheck, WatchCheck } from '../../api/contract'
import { nightChecks, watchChecks, weightPreview, weights } from '../preview/checkFixtures'
import { renderUi } from '../test/renderUi'
import { QuestionPage } from './QuestionPage'
import { WatchPage } from './WatchPage'
import { WeightsSection, type WeightsSectionProps } from './WeightsSection'

describe('QuestionPage', () => {
  function open(check: NightCheck) {
    const onAsk = vi.fn()
    renderUi(<QuestionPage question={check} check={{ status: 'ready', data: check }} onAsk={onAsk} />)
    return onAsk
  }

  it('asks another question from the two lists', () => {
    const onAsk = open(nightChecks.lowerHrv)

    fireEvent.change(screen.getByLabelText('Co sprawdzić'), { target: { value: 'nap' } })
    expect(onAsk).toHaveBeenCalledWith(expect.objectContaining({ cause: 'nap', effect: 'hrv' }))
    fireEvent.change(screen.getByLabelText('Na co patrzeć'), { target: { value: 'deepSleep' } })
    expect(onAsk).toHaveBeenCalledWith(expect.objectContaining({ cause: 'deficit', effect: 'deepSleep' }))
  })

  it('says next to a yes that it is no proof', () => {
    open(nightChecks.lowerHrv)

    expect(screen.getByRole('status')).toHaveTextContent('a nie dowód, że jedno powoduje drugie')
  })

  it('has every night in the table and in the picture', () => {
    open(nightChecks.noDifference)
    const { after, others, nights } = nightChecks.noDifference

    const picture = screen.getByRole('img')
    expect(picture).toHaveAccessibleName(
      expect.stringContaining(`Po treningu po 19:00, liczba nocy: ${after.nights}, średnio`),
    )
    expect(picture).toHaveAccessibleName(expect.stringContaining(`Pozostałe noce, liczba nocy: ${others.nights}`))
    expect(picture.querySelectorAll('circle')).toHaveLength(nights.length)
    expect(screen.getAllByRole('row', { hidden: true })).toHaveLength(nights.length + 1)
  })

  it('explains what a hard workout is with the number of this person', () => {
    open(nightChecks.longerSleep)

    expect(screen.getByText(/najcięższej ćwiartki.*TSS co najmniej 87\..*Policzone treningi: 216\./)).toBeInTheDocument()
  })

  it('counts the nights it left out', () => {
    open(nightChecks.tooFew)

    expect(screen.getByRole('heading', { name: 'Pominięte noce: 24' })).toBeInTheDocument()
    expect(screen.getByText('Zegarek nie zapisał nocy').nextSibling).toHaveTextContent('12')
  })

  it('has no picture without nights', () => {
    open(nightChecks.nothing)

    expect(screen.queryByRole('img')).not.toBeInTheDocument()
    expect(screen.getByText(/nie wiadomo, który był ciężki/)).toBeInTheDocument()
  })
})

describe('what a “yes” is worth', () => {
  it.each([
    ['pl', /około 5%, gdy takie dni są rozrzucone.*długimi okresami.*około 15%.*wygląda na większy, niż jest/],
    ['en', /about 5% when such days are spread.*long phases.*about 15%.*looks larger than it really is/],
  ] as const)('is said without promising too much: %s', (language, text) => {
    const check = nightChecks.lowerHrv
    renderUi(<QuestionPage question={check} check={{ status: 'ready', data: check }} onAsk={vi.fn()} />, language)

    expect(screen.getByText(text)).toBeInTheDocument()
  })
})

describe('WatchPage', () => {
  function open(check: WatchCheck) {
    renderUi(
      <WatchPage weeks={check.weeks} check={{ status: 'ready', data: check }}>
        {null}
      </WatchPage>,
    )
  }

  it('corrects only the line, and only when asked', () => {
    open(watchChecks.tooMuch)
    const button = screen.getByRole('button', { name: 'Popraw linię zegarka' })
    expect(screen.getByRole('img')).toHaveAccessibleName(expect.stringContaining('Według zegarka waga doszłaby do'))

    fireEvent.click(button)

    expect(button).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('img')).toHaveAccessibleName(expect.stringContaining('Po poprawce linia zegarka kończy się'))
    expect(screen.getByText(/Na innych ekranach liczby z zegarka zostają bez zmian/)).toBeInTheDocument()
  })

  it.each(['agrees', 'tooUncertain', 'tooFewDays', 'noWeights'] as const)('has nothing to correct: %s', name => {
    open(watchChecks[name])

    expect(screen.queryByRole('button', { name: 'Popraw linię zegarka' })).not.toBeInTheDocument()
  })

  it.each(['tooMuch', 'agrees', 'tooUncertain'] as const)('says what else gives the same signal: %s', name => {
    open(watchChecks[name])

    expect(screen.getByText(/niedokładne wpisy w Fitatu i zmiany ilości wody w ciele/)).toHaveTextContent(
      'Dni bez wpisów liczą się jak przeciętne. Jeśli jesz wtedy więcej, zegarek wygląda, jakby pokazywał za dużo.',
    )
    expect(screen.getByText(/dopiero od 12 tygodni/)).toBeInTheDocument()
  })

  it('links to every period and marks the current one', () => {
    open(watchChecks.agrees)

    const periods = within(screen.getByRole('navigation', { name: 'Okres' }))
    expect(periods.getAllByRole('link').map(link => link.getAttribute('href'))).toEqual([
      '/check/watch/3',
      '/check/watch/8',
      '/check/watch/12',
      '/check/watch/16',
    ])
    expect(periods.getByRole('link', { current: 'page' })).toHaveTextContent('16')
  })
})

describe('WeightsSection', () => {
  function open(changes: Partial<WeightsSectionProps> = {}) {
    const handlers = { onChange: vi.fn(), onChooseFile: vi.fn() }
    renderUi(
      <WeightsSection
        weights={{ status: 'ready', data: weights }}
        today="2026-12-22"
        isDemo={false}
        intervals={{ status: 'disconnected', fetchedAt: null }}
        request={null}
        chosenFile={null}
        {...handlers}
        {...changes}
      />,
    )
    return handlers
  }
  const type = (label: string, value: string) =>
    fireEvent.change(screen.getByLabelText(label), { target: { value } })
  const save = () => fireEvent.click(screen.getByRole('button', { name: 'Zapisz wagę' }))

  it('takes the weight of today, with a decimal comma', () => {
    const { onChange } = open()

    type('Waga w kg', '74,35')
    save()

    expect(onChange).toHaveBeenCalledWith({ kind: 'save', weight: { date: '2026-12-22', kg: 74.35 } })
  })

  it.each([
    ['2026-12-22', '', 'Waga w kg', 'Wpisz wagę od 20 do 400 kg.'],
    ['2026-12-22', '7,4', 'Waga w kg', 'Wpisz wagę od 20 do 400 kg.'],
    ['2026-12-23', '74', 'Dzień', 'Wybierz dzień, który już nadszedł.'],
  ])('refuses "%s" with "%s"', (date, kg, label, text) => {
    const { onChange } = open()

    type('Dzień', date)
    type('Waga w kg', kg)
    save()

    expect(onChange).not.toHaveBeenCalled()
    expect(screen.getByLabelText(label)).toHaveFocus()
    expect(screen.getByLabelText(label)).toHaveAccessibleDescription(text)
  })

  it('changes a weight in the form', () => {
    open()

    fireEvent.click(screen.getByRole('button', { name: 'Zmień wagę, 18 grudnia 2026' }))

    expect(screen.getByLabelText('Dzień')).toHaveValue('2026-12-18')
    expect(screen.getByLabelText('Waga w kg')).toHaveFocus()
  })

  it('deletes own weights but not fetched ones', () => {
    const { onChange } = open()

    expect(screen.queryByRole('button', { name: 'Usuń wagę, 21 grudnia 2026' })).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Usuń wagę, 22 grudnia 2026' }))

    expect(onChange).toHaveBeenCalledWith({ kind: 'delete', weight: weights.at(-1) })
  })

  it('brings a deleted weight back', () => {
    const weight = { date: '2026-12-22', kg: 73.4 }
    const { onChange } = open({ request: { change: { kind: 'delete', weight }, isSending: false, problem: null } })

    fireEvent.click(screen.getByRole('button', { name: 'Przywróć' }))

    expect(onChange).toHaveBeenCalledWith({ kind: 'save', weight })
  })

  it('shows what a file holds before saving it', () => {
    const file = new File(['made up'], 'waga.csv')
    const { onChange, onChooseFile } = open({ chosenFile: { file, preview: weightPreview, problem: null } })
    const preview = within(screen.getByRole('region', { name: 'Odczytano z pliku waga.csv' }))

    expect(preview.getByText('Ważenia').nextSibling).toHaveTextContent('212')
    expect(preview.getByText('Numery pominiętych wierszy: 15, 97.')).toBeInTheDocument()
    fireEvent.click(preview.getByRole('button', { name: 'Zapisz te ważenia' }))
    expect(onChange).toHaveBeenCalledWith({ kind: 'import', file, count: 212 })

    fireEvent.click(preview.getByRole('button', { name: 'Nie zapisuj' }))
    expect(onChooseFile).toHaveBeenCalledWith(null)
  })

  it.each([
    [undefined, 'Waga w tym pliku nie jest w kilogramach', /funty.*„Waga \(kg\)”/],
    ['en', 'The weights in this file are not in kilograms', /pounds.*“Weight \(kg\)”/],
  ] as const)('explains why a file in pounds was refused (%s)', (language, title, help) => {
    const file = new File(['made up'], 'waga.csv')
    renderUi(
      <WeightsSection
        weights={{ status: 'ready', data: weights }}
        today="2026-12-22"
        isDemo={false}
        intervals={{ status: 'disconnected', fetchedAt: null }}
        request={null}
        chosenFile={{ file, preview: null, problem: { code: 'weights_other_unit' } }}
        onChange={vi.fn()}
        onChooseFile={vi.fn()}
      />,
      language,
    )

    expect(screen.getByText(title)).toBeInTheDocument()
    expect(screen.getByText(help)).toBeInTheDocument()
  })

  it('fetches from intervals.icu only when it is connected', () => {
    const { onChange } = open({ intervals: { status: 'connected', fetchedAt: '2026-12-22T11:20:00Z' } })

    fireEvent.click(screen.getByRole('button', { name: 'Pobierz teraz' }))

    expect(onChange).toHaveBeenCalledWith({ kind: 'refresh' })
  })

  it('can only be read in the demo', () => {
    open({ isDemo: true })

    expect(screen.getByText('W demo waga jest zmyślona i nie można jej zmieniać.')).toBeInTheDocument()
    expect(screen.queryByLabelText('Waga w kg')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Zmień|Usuń|Pobierz/ })).not.toBeInTheDocument()
  })
})
