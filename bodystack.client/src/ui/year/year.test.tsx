import { fireEvent, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { YearView } from '../../api/year'
import { years } from '../preview/raceAndYearFixtures'
import { renderUi } from '../test/renderUi'
import { drawPoster, posterHeight, posterWidth } from './poster'
import { matches, yearFilters, yearMonths } from './yearDays'
import { YearPage } from './YearPage'

function renderYear(view: YearView = years.lastMonths, isDemo = false) {
  return renderUi(<YearPage year={view.year} view={{ status: 'ready', data: view }} isDemo={isDemo} onSavePicture={vi.fn()} />)
}

const wall = () => screen.getByRole('group', { name: /^Dni od/ })
const day = (date: RegExp) => within(wall()).getByRole('link', { name: date })

describe('YearPage', () => {
  it('has a link to every day that says what is in it', () => {
    renderYear()
    expect(within(wall()).getAllByRole('link')).toHaveLength(356)
    expect(day(/^1 stycznia 2026: 2150\skcal\szjedzonych i 2300\skcal\sspalonych\. Deficyt 150\skcal\.$/)).toHaveAttribute(
      'href',
      '/days/2026-01-01',
    )
  })

  it('reads a day when it is pointed at, and leads to it', () => {
    renderYear()
    // jsdom has no pointer types, so this is the keyboard's way.
    fireEvent.focus(day(/^3 stycznia 2026/))

    expect(screen.getByRole('link', { name: 'Otwórz ten dzień' })).toHaveAttribute('href', '/days/2026-01-03')
  })

  it('moves with the arrow keys, and is one stop for the Tab key', () => {
    renderYear()
    expect(within(wall()).getAllByRole('link').filter(link => link.tabIndex === 0)).toHaveLength(1)

    day(/^3 stycznia 2026/).focus()
    fireEvent.keyDown(document.activeElement!, { key: 'ArrowRight' })
    expect(document.activeElement).toHaveAttribute('href', '/days/2026-01-04')
    fireEvent.keyDown(document.activeElement!, { key: 'Home' })
    fireEvent.keyDown(document.activeElement!, { key: 'ArrowLeft' })
    expect(document.activeElement).toHaveAttribute('href', '/days/2026-01-01')
    expect(document.activeElement).toHaveAttribute('tabindex', '0')
  })

  it('goes from one long run to the next', () => {
    renderYear()
    fireEvent.click(screen.getByRole('button', { name: 'Biegi ponad 15 km' }))
    expect(screen.getByRole('status')).toHaveTextContent('Bieg ponad 15 km: 25 dni.')

    day(/^6 stycznia 2026/).focus()
    fireEvent.keyDown(document.activeElement!, { key: 'ArrowRight' })
    expect(document.activeElement).toHaveAttribute('href', '/days/2026-01-20')
  })

  it('lets the person choose a year', () => {
    renderYear(years.started)
    const choice = within(screen.getByRole('navigation', { name: 'Który rok pokazać' }))
    expect(choice.getAllByRole('link').map(link => link.getAttribute('href'))).toEqual(['/years', '/years/2026', '/years/2025'])
    expect(choice.getByRole('link', { name: '2025' })).toHaveAttribute('aria-current', 'page')
  })

  it('says when there is nothing to show', () => {
    renderYear(years.empty)
    expect(screen.getByRole('heading', { name: 'Nie ma tu jeszcze żadnych danych' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /PNG/ })).not.toBeInTheDocument()
  })
})

describe('the days of a year', () => {
  it('has twelve whole months, with nothing invented before the first data', () => {
    const months = yearMonths(years.started)
    expect(months.map(({ days }) => days.length)).toEqual([31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31])
    expect(months[9].days.findIndex(one => one !== null)).toBe(13)
  })

  it('highlights as many days as the server counts', () => {
    const { days, summary } = years.lastMonths
    for (const filter of yearFilters) {
      const count = days.filter(one => matches(one, filter)).length
      expect(count).toBe(filter === 'all' ? days.length : summary[filter])
    }
  })
})

describe('the poster', () => {
  const legend = { eaten: 'zjedzone', burned: 'spalone', longRun: 'spalone w dniu biegu ponad 15 km', gap: 'brak danych' }
  const draw = (view: YearView) =>
    drawPoster(view, { title: 'Wrzesień 2025 \u2013 październik 2026', counts: 'Dni', monthName: month => month, legend, footer: null })

  it('fits on the page', () => {
    for (const shape of draw(years.acrossYears)) {
      const right = shape.kind === 'text' ? shape.x + shape.text.length * shape.size * 0.5 : shape.x + shape.width
      expect(shape.x).toBeGreaterThanOrEqual(150)
      expect(right).toBeLessThanOrEqual(posterWidth - 140)
      expect(shape.y).toBeLessThan(posterHeight - 90)
    }
  })

  it('draws two stacks for every day, and a gap for every missing side', () => {
    const { days } = years.lastMonths
    const shapes = draw(years.lastMonths).filter(({ y }) => y < 2700)
    const missing = days.flatMap(one => [one.eaten, one.burned]).filter(kcal => kcal === null).length
    expect(shapes.filter(({ kind }) => kind === 'gap')).toHaveLength(missing)
    // Every month also has a line to stand on.
    expect(shapes.filter(({ kind }) => kind === 'box')).toHaveLength(2 * days.length - missing + 12)
  })

  it('is the only thing that is printed, and has no numbers of kcal', () => {
    renderYear(years.lastMonths, true)
    const poster = document.querySelector('body > .bodystack-poster')!
    expect(poster).toHaveTextContent(/^2026/)
    expect(poster).toHaveTextContent('Zmyślone dane z demo')
    expect(poster).not.toHaveTextContent(/kcal|@/)
  })
})
