import { fireEvent, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { DayView } from '../../api/contract'
import { DayPage } from '../day/DayPage'
import { days } from '../preview/fixtures'
import { renderUi } from '../test/renderUi'
import type { NumberName } from './numbers'
import { rules } from './rules'

function explain(day: DayView, number: NumberName, language: 'pl' | 'en' = 'pl') {
  return renderUi(<DayPage date={day.date} day={{ status: 'ready', data: day }} number={number} />, language)
}

const title = () => screen.getByRole('heading', { level: 2 }).textContent?.replaceAll('\u00a0', ' ')
const text = () => document.querySelector('[aria-live]')?.textContent?.replaceAll('\u00a0', ' ')
const stepNames = () => screen.getAllByRole('button').map(button => button.textContent)

function openStep(name: RegExp) {
  const button = screen.getByRole('button', { name })
  fireEvent.click(button)
  expect(button).toHaveAttribute('aria-pressed', 'true')
}

describe('burned', () => {
  it('goes from the samples to the result', () => {
    explain(days.deficit, 'burned')
    expect(stepNames()).toEqual(['1. Próbki', '2. Trening', '3. Nakładka', '4. Wynik'])
    expect(title()).toBe('Zegarek zapisał 1198 kcal ruchu w próbkach co 10 minut.')

    openStep(/Trening/)
    expect(title()).toBe('Suunto podaje dla tego treningu 980 kcal.')
    expect(text()).toContain('Zwykłe dodanie dałoby 2178 kcal.')

    openStep(/Nakładka/)
    expect(title()).toBe('Ten czas liczyłby się dwa razy, więc 588 kcal z próbek wypada.')

    openStep(/Wynik/)
    expect(title()).toBe('Do tego 1720 kcal spoczynku. Razem 3310 kcal.')
    expect(text()).toContain('610 + 980 + 1720 = 3310')
  })

  it('needs two steps without a workout', () => {
    explain(days.withoutWorkout, 'burned')

    expect(stepNames()).toEqual(['1. Próbki', '2. Wynik'])
    openStep(/Wynik/)
    expect(text()).toContain('1030 + 1720 = 2750')
  })

  it('says where the calories of a workout went when the watch has none', () => {
    explain(days.workoutWithoutKcal, 'burned', 'en')

    expect(text()).toContain('its movement stays in the samples')
  })

  it('says how much of a workout belongs to another day', () => {
    explain(days.workoutPastMidnight, 'burned')

    openStep(/Trening/)
    expect(title()).toBe('Na ten dzień przypada z treningu 1100 kcal.')
    expect(text()).toContain('Z całych 1980 kcal do tego dnia należy 1100 kcal.')
  })

  it('lists several workouts', () => {
    explain(days.severalWorkouts, 'burned')

    openStep(/Trening/)
    expect(title()).toBe('Treningi dają razem 1410 kcal.')
    expect(screen.getByText('Rower')).toBeInTheDocument()
  })
})

describe('eaten', () => {
  it('goes from products to meals to the result', () => {
    explain(days.deficit, 'eaten')
    expect(title()).toBe('Produkty z Fitatu dają razem 2640 kcal.')
    expect(screen.getByText('Płatki owsiane')).toBeInTheDocument()

    openStep(/Posiłki/)
    expect(screen.queryByText('Płatki owsiane')).not.toBeInTheDocument()

    openStep(/Wynik/)
    expect(text()).toContain('520 + 310 + 780 + 240 + 790 = 2640')
    expect(screen.getByText('Błonnik')).toBeInTheDocument()
  })
})

describe('sleep', () => {
  it('splits the night into stages', () => {
    explain(days.deficit, 'sleep')

    expect(title()).toBe('Noc trwała 7 h 40 min.')
    expect(screen.getByText('Sen głęboki')).toBeInTheDocument()
    expect(stepNames()).toEqual(['1. Noc', '2. Wynik'])
  })

  it('adds a nap', () => {
    explain(days.withNap, 'sleep', 'en')

    openStep(/Nap/)
    expect(title()).toBe('A nap adds 30 min.')
    openStep(/Result/)
    expect(title()).toBe('Together that is 8 h of sleep.')
  })
})

describe('balance', () => {
  it('takes burned away from eaten', () => {
    explain(days.deficit, 'balance')

    openStep(/Wynik/)
    expect(title()).toBe('Wyszło o 670 kcal więcej, niż weszło.')
    expect(text()).toContain('2640 − 3310 = −670')
  })

  it('says why there is none', () => {
    explain(days.withoutMeals, 'balance')

    expect(title()).toMatch('Ten dzień nie ma bilansu.')
    expect(screen.queryByRole('link', { name: 'Zjedzone' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Spalone' })).toBeInTheDocument()
  })
})

describe('the rule behind a number', () => {
  it('is linked from the last step only', () => {
    explain(days.deficit, 'burned')
    expect(screen.queryByRole('link', { name: 'Zobacz regułę w kodzie' })).not.toBeInTheDocument()

    openStep(/Wynik/)

    expect(screen.getByRole('link', { name: 'Zobacz regułę w kodzie' })).toHaveAttribute(
      'href',
      expect.stringMatching(/\/blob\/[^/]+\/BodyStack\.Server\/Domain\/Days\/BurnedCalculator\.cs$/),
    )
  })

  it.each(Object.values(rules).flatMap(({ rule, test }) => [rule, test]))('%s exists', path => {
    const sources = import.meta.glob('../../../../BodyStack.Server*/Domain/Days/*.cs')

    expect(Object.keys(sources)).toContain(`../../../../${path}`)
  })
})
