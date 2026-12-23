import { act, fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { DayView } from '../../api/contract'
import { days } from '../preview/fixtures'
import { renderUi } from '../test/renderUi'
import { DayPage } from './DayPage'

function renderDay(day: DayView, language: 'pl' | 'en' = 'pl') {
  return renderUi(<DayPage date={day.date} day={{ status: 'ready', data: day }} />, language)
}

describe('DayPage', () => {
  beforeEach(() => localStorage.clear())

  it('starts with stacks and shows the balance in words', () => {
    renderDay(days.deficit)

    expect(screen.getByRole('button', { name: 'Stosy' })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByText('Deficyt 670 kcal')).toBeInTheDocument()
    expect(screen.getByText('670 mniej')).toBeInTheDocument()
  })

  it('opens and closes the items of a meal', () => {
    renderDay(days.deficit)
    const dinner = screen.getByRole('button', { name: /Obiad\s780 kcal/ })

    fireEvent.click(dinner)
    expect(dinner).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getByText('Makaron pełnoziarnisty')).toBeInTheDocument()

    fireEvent.click(dinner)
    expect(screen.queryByText('Makaron pełnoziarnisty')).not.toBeInTheDocument()
  })

  it('keeps blocks that are too small for a label reachable', () => {
    renderDay(days.extreme)
    const small = screen.getByRole('list', { name: 'Zbyt małe, by podpisać je w stosie' })

    fireEvent.click(within(small).getByRole('button', { name: /Przekąska\s15 kcal/ }))

    expect(screen.getByText('Mięta')).toBeInTheDocument()
    expect(screen.getByText(/Oba stosy są niższe o 34%/)).toBeInTheDocument()
  })

  it('shows a workout without calories without calling it 0 kcal', () => {
    renderDay(days.workoutWithoutKcal)

    fireEvent.click(screen.getByRole('button', { name: /Pływanie\sbrak kcal/ }))

    expect(screen.getByText('Zegarek nie zapisał kalorii tego treningu.')).toBeInTheDocument()
    expect(screen.getByText('800 m')).toBeInTheDocument()
  })

  it('explains a workout that ran past midnight', () => {
    renderDay(days.workoutPastMidnight)

    fireEvent.click(screen.getByRole('button', { name: /Wędrówka/ }))

    expect(screen.getByText(/Trening przeszedł przez północ/)).toBeInTheDocument()
  })

  it('does not compare the stacks while the day is not over', () => {
    renderDay(days.current)

    expect(screen.getByText('Dzień jeszcze trwa')).toBeInTheDocument()
    expect(screen.queryByText(/mniej/)).not.toBeInTheDocument()
  })

  it.each(['Stosy', 'Zdanie'])('says that eaten calories are from intervals.icu, in the view "%s"', view => {
    renderDay(days.eatenElsewhere)
    fireEvent.click(screen.getByRole('button', { name: view }))

    expect(screen.getByText(/Zjedzone kalorie są z intervals\.icu.*Mogą być nieaktualne/)).toBeInTheDocument()
    expect(screen.queryByText(/NaN/)).not.toBeInTheDocument()
  })

  it('shows eaten calories from intervals.icu as one whole, with a balance', () => {
    renderDay(days.eatenElsewhere)

    expect(screen.getByText('Deficyt 830 kcal')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: /Cały dzień\s2480 kcal/ }))
    expect(screen.getByText(/jedną sumę na cały dzień, bez podziału na posiłki/)).toBeInTheDocument()
  })

  it.each([
    ['Stosy', 'Pobieramy dane z intervals.icu…'],
    ['Zdanie', /Na dane z intervals\.icu jeszcze czekamy\. Bilans pojawi się potem/],
  ])('waits for intervals.icu instead of calling the meals missing, in the view "%s"', (view, text) => {
    renderDay(days.waitingForIntervals)
    fireEvent.click(screen.getByRole('button', { name: view }))

    expect(screen.getByText(text)).toBeInTheDocument()
    expect(screen.queryByText(/Brakuje posiłków|nic nie zapisano/)).not.toBeInTheDocument()
  })

  it('says why a total from before the day ended gives no balance', () => {
    renderDay(days.eatenEarly)

    expect(screen.getByText('Bez bilansu')).toBeInTheDocument()
    expect(screen.getByText(/pobrano z intervals\.icu, zanim ten dzień się skończył/)).toBeInTheDocument()
  })

  it('says nothing about intervals.icu on a day with meals from Fitatu', () => {
    renderDay(days.deficit)
    expect(screen.queryByText(/intervals\.icu/)).not.toBeInTheDocument()
  })

  it('shows sleep and workouts from intervals.icu without a balance, and says why', () => {
    renderDay(days.watchElsewhere)

    const section = screen.getByRole('heading', { name: 'Z intervals.icu' }).closest('section')!
    expect(within(section).getByText('7 h 12 min')).toBeInTheDocument()
    expect(within(section).getByText('Bieg, 17:10')).toBeInTheDocument()
    expect(within(section).getByText(/bywa krótszy/)).toBeInTheDocument()
    expect(within(section).getByText(/do niczego ich nie dodajemy.*nie ma bilansu/)).toBeInTheDocument()
    expect(screen.getByText('Bez bilansu')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: /spalon/ })).not.toBeInTheDocument()
  })

  it('offers to reconnect when an expired connection is the reason for missing data', () => {
    renderUi(
      <DayPage
        date={days.withoutWatch.date}
        day={{ status: 'ready', data: days.withoutWatch }}
        connections={[{ service: 'suunto', status: 'expired' }]}
      />,
    )

    expect(screen.getByText('Połączenie z Suunto wygasło')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Połącz Suunto ponownie' })).toHaveAttribute('href', '/connections')
  })

  it.each([
    ['meals', days.waitingForMeals, 'Pobieramy posiłki…', /spalonych/],
    ['watch data', days.waitingForWatch, 'Pobieramy dane z zegarka…', /zjedzonych/],
  ])('shows one half while the %s are on their way, without calling them missing', (_, view, waiting, there) => {
    renderDay(view)

    expect(screen.getByText(waiting)).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: there })).toBeInTheDocument()
    expect(screen.getByText('Jeszcze bez bilansu')).toBeInTheDocument()
    expect(screen.queryByText(/Brak|Bez bilansu|nic nie zapisano|nic nie przysłał|brak danych/)).not.toBeInTheDocument()
  })

  it('says after a while that a service is slow', () => {
    vi.useFakeTimers()
    try {
      renderDay(days.waiting, 'en')
      act(() => void vi.advanceTimersByTime(20_000))

      expect(screen.getByText(/^Fitatu is slow to answer/)).toBeInTheDocument()
      expect(screen.getByText(/^Suunto is slow to answer/)).toBeInTheDocument()
    } finally {
      vi.useRealTimers()
    }
  })

  it('tells a half that could not be fetched from a missing one', () => {
    renderDay(days.watchFailed)

    expect(screen.getByText('Nie udało się pobrać danych z zegarka.')).toBeInTheDocument()
    expect(screen.getByText('Bez bilansu')).toBeInTheDocument()
    expect(screen.queryByText('Zegarek nic nie przysłał')).not.toBeInTheDocument()
  })

  it('keeps the details of a meal open when newer data comes', () => {
    const page = (view: DayView) => <DayPage date={view.date} day={{ status: 'ready', data: view }} />
    const { rerender } = renderUi(page(days.waitingForWatch))
    fireEvent.click(screen.getByRole('button', { name: /Obiad\s780 kcal/ }))

    rerender(page(days.deficit))

    expect(screen.getByText('Makaron pełnoziarnisty')).toBeInTheDocument()
    expect(screen.getByText('Deficyt 670 kcal')).toBeInTheDocument()
  })

  it('switches to a sentence, opens a phrase and remembers the choice', () => {
    const { unmount } = renderDay(days.deficit)

    fireEvent.click(screen.getByRole('button', { name: 'Zdanie' }))
    fireEvent.click(screen.getByRole('button', { name: /kcal zjedzonych/ }))
    expect(screen.getByText('Błonnik')).toBeInTheDocument()

    unmount()
    renderDay(days.surplus)
    expect(screen.getByRole('button', { name: 'Zdanie' })).toHaveAttribute('aria-pressed', 'true')
  })

  it('links to the days around it and stops at the last one', () => {
    renderUi(
      <DayPage date="2026-03-01" lastDate="2026-03-01" day={{ status: 'loading' }} />,
    )

    expect(screen.getByRole('link', { name: 'Poprzedni dzień' })).toHaveAttribute('href', '/days/2026-02-28')
    expect(screen.getByRole('link', { name: 'Następny dzień' })).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByRole('status')).toHaveTextContent('Wczytywanie dnia…')
  })

  it('says what went wrong and lets the person try again', () => {
    const onRetry = vi.fn()
    renderUi(
      <DayPage
        date="2026-12-21"
        day={{ status: 'failed', problem: { code: 'a_code_from_the_future' }, onRetry }}
      />,
      'en',
    )

    expect(screen.getByRole('alert')).toHaveTextContent('Something went wrong')
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(onRetry).toHaveBeenCalledOnce()
  })
})
