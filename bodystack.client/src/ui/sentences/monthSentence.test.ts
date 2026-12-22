import { describe, expect, it } from 'vitest'
import type { MonthView } from '../../api/contract'
import { month, months } from '../preview/fixtures'
import type { Language } from '../texts/format'
import { monthSentence } from './monthSentence'
import { plainText } from './sentence'

function read(view: MonthView, language: Language) {
  return plainText(monthSentence(view, language)).replaceAll('\u00a0', ' ')
}

describe('monthSentence', () => {
  it('describes a month that is still going', () => {
    expect(read(months.usual, 'pl')).toBe(
      'W grudniu średnio dziennie jest 2586 kcal zjedzonych i 2600 kcal spalonych. Od pierwszego bilans to −270 kcal. Dwa dni są niepełne.',
    )
    expect(read(months.usual, 'en')).toBe(
      'December is averaging 2,586 kcal eaten and 2,600 kcal burned a day. The balance since the 1st is −270 kcal. Two days are incomplete.',
    )
  })

  it('matches the Polish verb to the average', () => {
    const averages = { days: 20, eaten: 2453, burned: 2600, balance: -147 }

    expect(read({ ...months.usual, averages }, 'pl')).toContain(
      'W grudniu średnio dziennie są 2453 kcal zjedzone i 2600 kcal spalonych.',
    )
  })

  it('describes a finished month', () => {
    expect(read(months.finished, 'pl')).toBe(
      'W listopadzie średnio dziennie było 2358 kcal zjedzonych i 2600 kcal spalonych. Bilans całego miesiąca to −7030 kcal. Jeden dzień jest niepełny.',
    )
    expect(read(months.finished, 'en')).toBe(
      'November averaged 2,358 kcal eaten and 2,600 kcal burned a day. The balance for the whole month was −7,030 kcal. One day is incomplete.',
    )
  })

  it('says that days wait to be calculated, not that they are incomplete', () => {
    expect(read(months.pending, 'pl')).toMatch(/Pięć dni czeka na przeliczenie\.$/)
    expect(read(months.pending, 'pl')).not.toContain('niepełn')
    expect(read(months.pending, 'en')).toMatch(/Five days are waiting to be calculated\.$/)
  })

  it('does not invent averages', () => {
    expect(read(months.firstDay, 'pl')).toBe(
      'W grudniu nie ma jeszcze pełnego dnia, więc nie ma też średnich ani bilansu.',
    )
    expect(read(months.firstDay, 'en')).toBe(
      'December has no complete days yet, so there are no averages and no balance.',
    )
  })

  it('writes "we wrześniu"', () => {
    expect(read(month('2026-09', { balances: [10] }), 'pl')).toMatch(/^We wrześniu/)
  })
})
