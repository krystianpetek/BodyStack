import type { CheckCause, CheckEffect, NightCheck, WatchCheck } from '../../api/contract'
import { createFormat, type Format, type Language } from '../texts/format'

/** What was found, with the part to highlight, and what else has to be known to read it well. */
export interface CheckSentence {
  /** Holds `{result}` at most once. */
  template: string
  result?: string
  help: string
}

type Direction = 'more' | 'less'

interface CheckWording {
  after: Record<CheckCause, string>
  difference(effect: CheckEffect, after: string): string
  /** For example "niższe o 7,0 ms". */
  change(effect: CheckEffect, direction: Direction, amount: string): string
  likelyRange(from: string, to: string): string
  noDifference(effect: CheckEffect, after: string): string
  measured(difference: string, from: string, to: string): string
  tooFewNights(needed: number, after: string, counts: [after: number, others: number]): [string, string]

  watchDifference(direction: Direction): string
  watchAgrees: string
  watchNumbers(watch: string, body: string, margin: string): string
  watchRange(from: string, to: string): string
  watchMeasured(excess: string, margin: string): string
  watchTooUncertain(isLongest: boolean): string
  watchUncertainty(margin: string | null, isLongest: boolean): string
  watchTooShort(neededWeeks: number): string
  noWeights: [string, string]
  tooFewWeights(count: number, needed: number): [string, string]
  weightsTooClose: [string, string]
  tooFewDays(count: number, needed: number): [string, string]
}

const polish: CheckWording = {
  after: {
    lateWorkout: 'Po treningu zakończonym po 19:00',
    deficit: 'Po dniu z deficytem ponad 500 kcal',
    hardWorkout: 'Po dniu z ciężkim treningiem',
    longRun: 'Po dniu z długim biegiem',
    nap: 'Po dniu z drzemką',
  },
  difference: (effect, after) => {
    const subject: Record<CheckEffect, string> = {
      hrv: 'HRV w nocy było',
      lowestHeartRate: 'najniższe tętno w nocy było',
      deepSleep: 'głęboki sen był',
      sleepLength: 'sen był',
    }
    return `Tak. ${after} ${subject[effect]} średnio {result}.`
  },
  change: (effect, direction, amount) => {
    const words: Record<CheckEffect, Record<Direction, string>> = {
      hrv: { more: 'wyższe', less: 'niższe' },
      lowestHeartRate: { more: 'wyższe', less: 'niższe' },
      deepSleep: { more: 'dłuższy', less: 'krótszy' },
      sleepLength: { more: 'dłuższy', less: 'krótszy' },
    }
    return `${words[effect][direction]} o ${amount}`
  },
  likelyRange: (from, to) => `Prawdopodobny zakres różnicy: od ${from} do ${to}.`,
  noDifference: (effect, after) => {
    const clause: Record<CheckEffect, string> = {
      hrv: 'HRV w nocy było podobne jak zwykle',
      lowestHeartRate: 'najniższe tętno w nocy było podobne jak zwykle',
      deepSleep: 'głęboki sen trwał podobnie jak zwykle',
      sleepLength: 'sen trwał podobnie jak zwykle',
    }
    return `Nie widać różnicy. ${after} ${clause[effect]}.`
  },
  measured: (difference, from, to) =>
    `Zmierzona różnica to ${difference}, a prawdopodobny zakres sięga od ${from} do ${to}. Zero też się w nim mieści. Mała różnica może się więc ukrywać.`,
  tooFewNights: (needed, after, [count, others]) => [
    'Za mało nocy, żeby odpowiedzieć.',
    `${after}: nocy ${count}. Pozostałych nocy: ${others}. W każdej grupie potrzeba co najmniej ${needed}.`,
  ],

  watchDifference: direction =>
    `Zegarek pokazuje o około {result} ${direction === 'more' ? 'więcej' : 'mniej'}, niż wynika z jedzenia i wagi.`,
  watchAgrees: 'Zegarek zgadza się z jedzeniem i wagą.',
  watchNumbers: (watch, body, margin) =>
    `Zegarek podaje ${watch} dziennie, a z jedzenia i wagi wychodzi ${body}, z dokładnością do ${margin}.`,
  watchRange: (from, to) => `Prawdopodobny zakres różnicy: od ${from} do ${to}.`,
  watchMeasured: (excess, margin) =>
    `Zmierzona różnica to ${excess}, z dokładnością do ${margin}, więc może jej wcale nie być.`,
  watchTooUncertain: isLongest =>
    isLongest ? 'Dane są zbyt rozrzucone, żeby ocenić zegarek.' : 'Ten okres jest za krótki, żeby ocenić zegarek.',
  watchUncertainty: (margin, isLongest) =>
    [
      margin
        ? `Wynik mógłby się mylić o ${margin} w każdą stronę, a przydatny jest dopiero przy 5% lub mniej.`
        : 'Liczby z tego okresu przeczą sobie nawzajem.',
      isLongest ? 'Pomogą częstsze ważenie i mniej dni bez danych.' : 'Wybierz dłuższy okres.',
    ].join(' '),
  watchTooShort: needed =>
    `Potrzeba co najmniej ${needed} tygodni. W krótszym okresie wynik często tylko przypadkiem wygląda na dokładny.`,
  noWeights: [
    'Do oceny zegarka potrzebna jest Twoja waga.',
    'Wystarczą dwa lub trzy ważenia w tygodniu, najlepiej rano. Połącz intervals.icu albo wpisz wagę poniżej.',
  ],
  tooFewWeights: (count, needed) => [
    'Za mało ważeń, żeby ocenić zegarek.',
    `Ważenia w tym okresie: ${count}. Potrzeba co najmniej ${needed}, czyli dwóch na tydzień.`,
  ],
  weightsTooClose: [
    'Ważenia są zbyt blisko siebie, żeby ocenić zegarek.',
    'Między pierwszym a ostatnim musi minąć co najmniej dwie trzecie okresu.',
  ],
  tooFewDays: (count, needed) => [
    'Za mało pełnych dni, żeby ocenić zegarek.',
    `Pełne dni w tym okresie: ${count}. Potrzeba co najmniej ${needed}. Pełny dzień ma i posiłki, i dane z zegarka.`,
  ],
}

const english: CheckWording = {
  after: {
    lateWorkout: 'After a workout that ended past 19:00',
    deficit: 'After a day with a deficit over 500 kcal',
    hardWorkout: 'After a day with a hard workout',
    longRun: 'After a day with a long run',
    nap: 'After a day with a nap',
  },
  difference: (effect, after) => {
    const subject: Record<CheckEffect, string> = {
      hrv: 'HRV at night',
      lowestHeartRate: 'the lowest heart rate at night',
      deepSleep: 'deep sleep',
      sleepLength: 'sleep',
    }
    return `Yes. ${after}, ${subject[effect]} was {result} on average.`
  },
  change: (effect, direction, amount) => {
    const isTime = effect === 'deepSleep' || effect === 'sleepLength'
    return `${amount} ${direction === 'more' ? (isTime ? 'longer' : 'higher') : isTime ? 'shorter' : 'lower'}`
  },
  likelyRange: (from, to) => `The difference is likely between ${from} and ${to}.`,
  noDifference: (effect, after) => {
    const clause: Record<CheckEffect, string> = {
      hrv: 'HRV at night was much the same as usual',
      lowestHeartRate: 'the lowest heart rate at night was much the same as usual',
      deepSleep: 'deep sleep lasted much the same as usual',
      sleepLength: 'sleep lasted much the same as usual',
    }
    return `No visible difference. ${after}, ${clause[effect]}.`
  },
  measured: (difference, from, to) =>
    `The measured difference is ${difference}, and the likely range runs from ${from} to ${to}. That includes zero, so a small difference may still be hiding.`,
  tooFewNights: (needed, after, [count, others]) => [
    'Too few nights to answer.',
    `${after}: ${count} ${count === 1 ? 'night' : 'nights'}. Other nights: ${others}. Each group needs at least ${needed}.`,
  ],

  watchDifference: direction =>
    `The watch shows about {result} ${direction === 'more' ? 'more' : 'less'} than food and weight imply.`,
  watchAgrees: 'The watch agrees with food and weight.',
  watchNumbers: (watch, body, margin) =>
    `The watch says ${watch} a day. Food and weight come to ${body}, give or take ${margin}.`,
  watchRange: (from, to) => `The difference is likely between ${from} and ${to}.`,
  watchMeasured: (excess, margin) =>
    `The measured difference is ${excess}, give or take ${margin}, so there may be none at all.`,
  watchTooUncertain: isLongest =>
    isLongest ? 'The data is too scattered to judge the watch.' : 'This period is too short to judge the watch.',
  watchUncertainty: (margin, isLongest) =>
    [
      margin
        ? `The result could be off by ${margin} either way, and it is only useful at 5% or less.`
        : 'The numbers from this period contradict each other.',
      isLongest ? 'Weighing more often and fewer days without data will help.' : 'Choose a longer period.',
    ].join(' '),
  watchTooShort: needed =>
    `It takes at least ${needed} weeks. Over a shorter period a result often looks exact only by chance.`,
  noWeights: [
    'Judging the watch takes your weight.',
    'Two or three weigh-ins a week are enough, ideally in the morning. Connect intervals.icu or enter your weight below.',
  ],
  tooFewWeights: (count, needed) => [
    'Too few weigh-ins to judge the watch.',
    `Weigh-ins in this period: ${count}. At least ${needed} are needed, which is two a week.`,
  ],
  weightsTooClose: [
    'The weigh-ins are too close together to judge the watch.',
    'At least two thirds of the period must lie between the first and the last.',
  ],
  tooFewDays: (count, needed) => [
    'Too few complete days to judge the watch.',
    `Complete days in this period: ${count}. At least ${needed} are needed. A complete day has both meals and watch data.`,
  ],
}

const wordings: Record<Language, CheckWording> = { pl: polish, en: english }
const minus = '\u2212'

/** A value of an effect with its unit. Sleep is in minutes. */
export function effectValue(effect: CheckEffect, value: number, format: Format, language: Language): string {
  if (effect === 'hrv') return `${format.fixed(value, 1)}\u00a0ms`
  if (effect === 'lowestHeartRate') return `${format.fixed(value, 1)}\u00a0${language === 'pl' ? 'ud./min' : 'bpm'}`
  return format.duration(value * 60)
}

export function nightSentence(check: NightCheck, language: Language): CheckSentence {
  const wording = wordings[language]
  const format = createFormat(language)
  const after = wording.after[check.cause]
  const amount = (value: number) => effectValue(check.effect, Math.abs(value), format, language)
  const signedAmount = (value: number) => (value < 0 ? minus : '') + amount(value)

  if (check.answer === 'tooFewNights' || check.difference === null || check.margin === null) {
    const [template, help] = wording.tooFewNights(check.neededNights, after, [check.after.nights, check.others.nights])
    return { template, help }
  }

  const { difference, margin } = check
  if (check.answer === 'noDifference') {
    return {
      template: wording.noDifference(check.effect, after),
      help: wording.measured(signedAmount(difference), signedAmount(difference - margin), signedAmount(difference + margin)),
    }
  }
  const size = Math.abs(difference)
  return {
    template: wording.difference(check.effect, after),
    result: wording.change(check.effect, difference > 0 ? 'more' : 'less', amount(difference)),
    help: wording.likelyRange(amount(size - margin), amount(size + margin)),
  }
}

export function watchSentence(check: WatchCheck, language: Language): CheckSentence {
  const wording = wordings[language]
  const format = createFormat(language)
  const { answer, excess, excessMargin, watchKcal, bodyKcal, bodyMargin } = check
  const margin = excessMargin === null ? null : `${format.number(excessMargin * 100, 1)}%`
  const isLongest = check.weeks === Math.max(...check.periods)
  const plain = ([template, help]: [string, string]): CheckSentence => ({ template, help })

  if (answer === 'tooFewWeights') {
    if (check.weights.length === 0) return plain(wording.noWeights)
    return plain(
      check.weights.length < check.neededWeights
        ? wording.tooFewWeights(check.weights.length, check.neededWeights)
        : wording.weightsTooClose,
    )
  }
  if (answer === 'tooFewDays') return plain(wording.tooFewDays(check.completeDays, check.neededDays))
  if (
    answer === 'tooUncertain' ||
    excess === null ||
    excessMargin === null ||
    margin === null ||
    watchKcal === null ||
    bodyKcal === null ||
    bodyMargin === null
  ) {
    return {
      template: wording.watchTooUncertain(isLongest),
      help: check.weeks < check.reliableWeeks ? wording.watchTooShort(check.reliableWeeks) : wording.watchUncertainty(margin, isLongest),
    }
  }

  const numbers = wording.watchNumbers(format.kcal(watchKcal), format.kcal(bodyKcal), format.kcal(bodyMargin))
  if (answer === 'noDifference') {
    const measured = `${excess < 0 ? minus : ''}${format.number(Math.abs(excess) * 100, 1)}%`
    return { template: wording.watchAgrees, help: `${numbers} ${wording.watchMeasured(measured, margin)}` }
  }
  const size = Math.abs(excess)
  const range = [size - excessMargin, size + excessMargin].map(share => `${format.number(share * 100, 1)}%`)
  return {
    template: wording.watchDifference(excess > 0 ? 'more' : 'less'),
    result: format.percent(size),
    help: `${numbers} ${wording.watchRange(range[0], range[1])}`,
  }
}
