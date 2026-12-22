import { describe, expect, it } from 'vitest'
import type { YearDay } from '../../api/year'
import { years } from '../preview/raceAndYearFixtures'
import type { Language } from '../texts/format'
import { plainHighlighted } from './highlight'
import { yearDaySentence, yearFilterSentence } from './yearSentence'

const complete: YearDay = {
  date: '2026-05-12',
  state: 'complete',
  missing: [],
  pending: false,
  eaten: 2453,
  burned: 2601,
  balance: -148,
  run: null,
}

function read(changes: Partial<YearDay>, language: Language) {
  return plainHighlighted(yearDaySentence({ ...complete, ...changes }, language)).replaceAll('\u00a0', ' ')
}

describe('yearDaySentence', () => {
  it('matches the Polish words to the numbers', () => {
    expect(read({}, 'pl')).toBe('12 maja 2026: 2453 kcal zjedzone i 2601 kcal spalonych. Deficyt 148 kcal.')
    expect(read({ eaten: 2700, balance: 99, run: 16_240 }, 'pl')).toBe(
      '12 maja 2026: 2700 kcal zjedzonych i 2601 kcal spalonych. Nadwyżka 99 kcal. Najdłuższy bieg: 16,2 km.',
    )
  })

  it('reads the same in English', () => {
    expect(read({ run: 16_240 }, 'en')).toBe(
      '12 May 2026: 2,453 kcal eaten and 2,601 kcal burned. A deficit of 148 kcal. Longest run: 16.2 km.',
    )
  })

  it('never gives a balance when something is missing', () => {
    const gap = { state: 'incomplete', balance: null } as const
    expect(read({ ...gap, eaten: null, missing: ['meals'] }, 'pl')).toBe(
      '12 maja 2026: 2601 kcal spalonych. Brakuje posiłków, więc nie ma bilansu.',
    )
    expect(read({ ...gap, eaten: null, burned: null, missing: ['meals', 'watch'] }, 'pl')).toBe(
      '12 maja 2026: brakuje posiłków i danych z zegarka, więc nie ma bilansu.',
    )
    expect(read({ ...gap, eaten: null, burned: null, pending: true }, 'en')).toBe(
      '12 May 2026: the day is waiting to be calculated.',
    )
    expect(read({ state: 'current', balance: null }, 'en')).toContain('The day is not over yet.')
  })
})

describe('yearFilterSentence', () => {
  it.each([
    [1, '1 dzień'],
    [2, '2 dni'],
    [25, '25 dni'],
  ])('counts %i days', (count, text) => {
    const view = { ...years.lastMonths, summary: { ...years.lastMonths.summary, longRuns: count } }
    expect(plainHighlighted(yearFilterSentence(view, 'longRuns', 'pl')).replaceAll('\u00a0', ' ')).toBe(
      `Bieg ponad 15 km: ${text}.`,
    )
  })
})
