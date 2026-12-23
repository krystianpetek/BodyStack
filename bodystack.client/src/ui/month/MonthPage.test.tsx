import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { MonthView } from '../../api/contract'
import { months } from '../preview/fixtures'
import { renderUi } from '../test/renderUi'
import type { MonthActionsProps } from './MonthActions'
import { MonthPage } from './MonthPage'

function renderMonth(view: MonthView, actions: Partial<MonthActionsProps> = {}) {
  const props: MonthActionsProps = {
    recalculation: null,
    onRecalculate: vi.fn(),
    onDownloadCsv: vi.fn(),
    csvProblem: null,
    ...actions,
  }
  renderUi(<MonthPage month={view.month} view={{ status: 'ready', data: view }} {...props} />)
  return props
}

describe('MonthPage', () => {
  beforeEach(() => localStorage.clear())

  it('describes every day in words and links to it', () => {
    renderMonth(months.usual)

    expect(
      screen.getByRole('link', {
        name: /^poniedziałek, 21 grudnia: deficyt 670\skcal, bilans od początku miesiąca −270\skcal$/,
      }),
    ).toHaveAttribute('href', '/days/2026-12-21')
    expect(screen.getByRole('link', { name: /9 grudnia: brakuje posiłków/ })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /22 grudnia: dzień jeszcze trwa/ })).toBeInTheDocument()
  })

  it('writes no value next to a day that is still to come', () => {
    renderMonth(months.usual)

    expect(screen.getByRole('link', { name: /22 grudnia/ })).toHaveTextContent(/trwa$/)
    expect(screen.getByRole('link', { name: /23 grudnia/ })).toHaveTextContent(/śr\.$/)
  })

  it('points to the recalculation instead of saying that meals are missing', () => {
    renderMonth(months.pending)

    expect(screen.getByRole('link', { name: /8 października: dzień czeka na przeliczenie/ })).toBeInTheDocument()
    expect(screen.getByText(/Dni do przeliczenia: 5/)).toHaveTextContent('Przelicz miesiąc')
    expect(screen.queryByRole('link', { name: /brakuje/ })).not.toBeInTheDocument()
  })

  it('shows progress and does not start twice', () => {
    const { onRecalculate } = renderMonth(months.usual, {
      recalculation: { month: '2026-12', done: 12, total: 31, error: null },
    })

    expect(screen.getByRole('progressbar', { name: 'Przeliczone dni: 12 z 31' })).toHaveValue(12)
    fireEvent.click(screen.getByRole('button', { name: 'Przeliczanie…' }))
    expect(onRecalculate).not.toHaveBeenCalled()
  })

  it('explains why the CSV cannot be downloaded yet', () => {
    renderMonth(months.pending, {
      csvProblem: { code: 'month_incomplete', missingDays: ['2026-10-08', '2026-10-09'] },
    })

    expect(screen.getByRole('alert')).toHaveTextContent('Dni do przeliczenia: 2. Najpierw przelicz miesiąc')
  })

  it('recalculates and downloads', () => {
    const { onRecalculate, onDownloadCsv } = renderMonth(months.usual)

    fireEvent.click(screen.getByRole('button', { name: 'Przelicz miesiąc' }))
    fireEvent.click(screen.getByRole('button', { name: 'Pobierz posiłki (CSV)' }))

    expect(onRecalculate).toHaveBeenCalledOnce()
    expect(onDownloadCsv).toHaveBeenCalledOnce()
  })

  it('shows how the average came about in the sentence view', () => {
    renderMonth(months.usual)

    fireEvent.click(screen.getByRole('button', { name: 'Zdanie' }))
    fireEvent.click(screen.getByRole('button', { name: /kcal zjedzonych/ }))

    expect(screen.getByText('Najwięcej, 20 grudnia')).toBeInTheDocument()
    expect(screen.getByText('Najmniej, 21 grudnia')).toBeInTheDocument()
  })

  it('says what to do when the month has no data', () => {
    renderMonth(months.empty)

    expect(screen.getByRole('heading', { name: 'W tym miesiącu nie ma jeszcze danych' })).toBeInTheDocument()
  })
})
