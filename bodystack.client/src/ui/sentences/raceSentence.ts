import type { Estimate, Race } from '../../api/races'
import { createFormat, type Format, type Language } from '../texts/format'
import type { Highlighted } from './highlight'

interface RaceSentence {
  title: Highlighted
  /** Whole sentences, each on its own. */
  details: string[]
}

/** Says whether the carbohydrate lasts, with a range wherever the answer is uncertain. */
export function raceSentence(estimate: Estimate, race: Race, language: Language): RaceSentence {
  const format = createFormat(language)
  const wording = wordings[language]
  const kilometers = (value: number) => format.kilometers(roundKilometers(value, race))
  const { runsLow, couldRunLowAt, finish } = estimate

  const details: (string | false)[] = []
  let title: Highlighted
  if (runsLow) {
    title = wording.runsLow(kilometers(runsLow.kilometer))
    const early = kilometers(runsLow.early ?? 0)
    details.push(
      wording.leftToRun(kilometers(race.distanceMeters / 1000 - runsLow.kilometer)),
      wording.lowRange(early, runsLow.late === null ? null : kilometers(runsLow.late)),
      wording.advice,
    )
  } else {
    title = wording.lasts(approximateGrams(finish.value, format))
    details.push(
      wording.finishRange(
        format.number(roundTo(finish.low, 10)),
        approximateGrams(finish.high, format),
        roundTo(finish.low, 10) === 0,
      ),
      couldRunLowAt !== null && wording.couldRunLow(kilometers(couldRunLowAt)),
    )
  }

  return {
    title,
    details: [
      ...details,
      wording.used(
        format.kcal(roundTo(estimate.kcal, 50)),
        approximateGrams(estimate.carbohydrateUsed, format),
      ),
      estimate.intensity > 100 && wording.tooFast,
    ].filter(detail => detail !== false),
  }
}

/** Nobody can tell the store to a gram, so the digits do not pretend otherwise. */
export function approximateGrams(value: number, format: Format): string {
  return `${format.number(roundTo(value, 10))}\u00a0g`
}

function roundTo(value: number, step: number): number {
  return Math.round(value / step) * step
}

/** Whole kilometres, but tenths on a short race, where a kilometre is a lot. */
function roundKilometers(value: number, race: Race): number {
  return race.distanceMeters < 10_000 ? Math.round(value * 10) / 10 : Math.round(value)
}

interface Wording {
  runsLow(kilometers: string): Highlighted
  lowRange(early: string, late: string | null): string
  leftToRun(kilometers: string): string
  advice: string
  lasts(grams: string): Highlighted
  finishRange(low: string, high: string, canBeZero: boolean): string
  couldRunLow(kilometers: string): string
  used(kcal: string, grams: string): string
  tooFast: string
}

const wordings: Record<Language, Wording> = {
  pl: {
    runsLow: kilometers => [
      'Paliwa zacznie brakować około ',
      { text: kilometers, tone: 'eaten' },
      ' od startu.',
    ],
    lowRange: (early, late) =>
      late === null
        ? `Może się to stać już po ${early}, a może wcale.`
        : early === late
          ? `Najpewniej stanie się to po ${early}.`
          : `Może się to stać już po ${early} albo dopiero po ${late}.`,
    leftToRun: kilometers => `Do mety zostanie wtedy około ${kilometers}.`,
    advice: 'Dodaj żel, zjedz więcej dzień wcześniej albo zwolnij.',
    lasts: grams => ['Paliwa powinno starczyć do mety. Zostanie około ', { text: grams, tone: 'light' }, '.'],
    finishRange: (low, high, canBeZero) =>
      canBeZero
        ? `Na mecie może zostać do ${high} węglowodanów, ale może też nie zostać nic.`
        : `Na mecie może zostać od ${low} do ${high} węglowodanów.`,
    couldRunLow: kilometers =>
      `Jeśli pójdzie gorzej, niż wynika z obliczeń, paliwa zacznie brakować po ${kilometers}.`,
    used: (kcal, grams) => `Bieg zużyje około ${kcal}, w tym około ${grams} węglowodanów.`,
    tooFast: 'Ten czas jest nierealny: wymaga większej wydolności, niż masz.',
  },
  en: {
    runsLow: kilometers => ['Fuel will start to run low about ', { text: kilometers, tone: 'eaten' }, ' in.'],
    lowRange: (early, late) =>
      late === null
        ? `It could happen as early as ${early}, or not at all.`
        : early === late
          ? `It will most likely happen at ${early}.`
          : `It could happen as early as ${early} or as late as ${late}.`,
    leftToRun: kilometers => `The finish will still be about ${kilometers} away.`,
    advice: 'Add a gel, eat more the day before or slow down.',
    lasts: grams => ['Fuel should last to the finish, with about ', { text: grams, tone: 'light' }, ' left.'],
    finishRange: (low, high, canBeZero) =>
      canBeZero
        ? `Up to ${high} of carbohydrate may be left at the finish, but there may also be none.`
        : `Between ${low} and ${high} of carbohydrate may be left at the finish.`,
    couldRunLow: kilometers => `If things go worse than expected, fuel will start to run low at ${kilometers}.`,
    used: (kcal, grams) => `The race will use about ${kcal}, including about ${grams} of carbohydrate.`,
    tooFast: 'This time is not realistic: it takes more aerobic capacity than you have.',
  },
}
