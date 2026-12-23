import { describe, expect, it } from 'vitest'
import type { Estimate } from '../../api/races'
import { estimate, lasting, races } from '../preview/raceAndYearFixtures'
import type { Language } from '../texts/format'
import { plainHighlighted } from './highlight'
import { raceSentence } from './raceSentence'

function read(value: Estimate, language: Language, race = races.mountains as Parameters<typeof raceSentence>[1]) {
  const { title, details } = raceSentence(value, race, language)
  return [plainHighlighted(title), ...details].join(' ').replaceAll('\u00a0', ' ')
}

describe('raceSentence', () => {
  it('says where the fuel runs low, and how uncertain that is', () => {
    expect(read(estimate(), 'pl')).toBe(
      'Paliwa zacznie brakować około 19 km od startu. Do mety zostanie wtedy około 2 km. Może się to stać już po 13 km, a może wcale. Dodaj żel, zjedz więcej dzień wcześniej albo zwolnij. Bieg zużyje około 2150 kcal, w tym około 320 g węglowodanów.',
    )
    expect(read(estimate({ runsLow: { early: 11.2, kilometer: 14.6, late: 18.8 } }), 'en')).toBe(
      'Fuel will start to run low about 15 km in. The finish will still be about 6 km away. It could happen as early as 11 km or as late as 19 km. Add a gel, eat more the day before or slow down. The race will use about 2,150 kcal, including about 320 g of carbohydrate.',
    )
  })

  it.each([
    [21_100, 16.6, '17 km', '4 km'],
    [21_100, 15.5, '16 km', '5 km'],
    [21_100, 20.7, '20,7 km', '0,4 km'],
    [42_195, 30.4, '30 km', '12 km'],
    [8_500, 5.14, '5,1 km', '3,4 km'],
  ])('splits %i m at %d km into parts that add up', (distanceMeters, kilometer, before, after) => {
    const runsLow = { early: 5, kilometer, late: null }
    expect(read(estimate({ runsLow }), 'pl', { ...races.mountains, distanceMeters })).toContain(
      `około ${before} od startu. Do mety zostanie wtedy około ${after}.`,
    )
  })

  it('says how much is left as a range', () => {
    expect(read(lasting, 'pl')).toBe(
      'Paliwa powinno starczyć do mety. Zostanie około 140 g. Na mecie może zostać od 40 do 240 g węglowodanów. Jeśli pójdzie gorzej, niż wynika z obliczeń, paliwa zacznie brakować po 21 km. Bieg zużyje około 2150 kcal, w tym około 320 g węglowodanów.',
    )
    expect(read({ ...lasting, finish: { low: 0, value: 60, high: 151 }, couldRunLowAt: null }, 'en')).toContain(
      'Up to 150 g of carbohydrate may be left at the finish, but there may also be none.',
    )
  })

  it('uses tenths of a kilometre on a short race', () => {
    const early = estimate({ runsLow: { early: 6.2, kilometer: 7.4, late: 8.3 } })
    expect(read(early, 'pl', races.withoutFile)).toContain('około 7,4 km od startu. Do mety zostanie wtedy około 1,1 km.')
  })

  it('warns about a time that nobody could keep up', () => {
    expect(read(estimate({ intensity: 118 }), 'pl')).toContain('Ten czas jest nierealny')
    expect(read(estimate({ intensity: 100 }), 'pl')).not.toContain('nierealny')
  })
})
