import type { YearDay, YearView } from '../../api/year'
import type { YearFilter } from '../year/yearDays'
import { createFormat, type Language } from '../texts/format'
import type { Highlighted } from './highlight'
import { wordings as dayWordings } from './sentence'

const space = '\u00a0'

/** One day of the year, short enough to read while moving over the picture. */
export function yearDaySentence(day: YearDay, language: Language): Highlighted {
  const format = createFormat(language)
  const words = dayWordings[language]
  const wording = wordings[language]
  const eaten = day.eaten !== null && {
    text: `${format.kcal(day.eaten)}${space}${words.eaten(day.eaten)}`,
    tone: 'eaten' as const,
  }
  const burned = day.burned !== null && {
    text: `${format.kcal(day.burned)}${space}${words.burned(day.burned)}`,
    tone: 'burned' as const,
  }
  const known = [eaten, burned].filter(phrase => phrase !== false)
  const energy: Highlighted = known.flatMap((phrase, index) => [index === 0 ? ': ' : wording.and, phrase])

  const run: Highlighted =
    day.run === null ? [] : [wording.run, { text: format.distance(day.run), tone: 'light' }, '.']

  return [format.fullDate(day.date), ...energy, `${energy.length > 0 ? '. ' : ': '}${ending()}`, ...run]

  function ending(): string {
    const text = endingText()
    return energy.length > 0 ? text : text.charAt(0).toLowerCase() + text.slice(1)
  }

  function endingText(): string {
    if (day.state === 'current') return wording.current
    if (day.pending) return wording.pending
    if (day.balance === null) return day.missing.length > 1 ? wording.missingBoth : wording.missing[day.missing[0]]
    return wording.balance(day.balance, format.kcal(Math.abs(day.balance)))
  }
}

/** What the picture shows before a day is chosen. */
export function yearFilterSentence(view: YearView, filter: YearFilter, language: Language): Highlighted {
  const wording = wordings[language]
  if (filter === 'all') return [wording.intro]
  const count = view.summary[filter]
  return [`${wording.filtered[filter]}: `, { text: wording.days(count), tone: 'light' }, '.']
}

interface Wording {
  intro: string
  and: string
  balance(balance: number, amount: string): string
  current: string
  pending: string
  missing: Record<'meals' | 'watch', string>
  missingBoth: string
  run: string
  days(count: number): string
  filtered: Record<Exclude<YearFilter, 'all'>, string>
}

const wordings: Record<Language, Wording> = {
  pl: {
    intro: 'Każdy dzień to dwa małe stosy.',
    and: ' i ',
    balance: (balance, amount) =>
      balance === 0 ? 'Bilans wyszedł na zero.' : balance < 0 ? `Deficyt ${amount}.` : `Nadwyżka ${amount}.`,
    current: 'Dzień jeszcze trwa.',
    pending: 'Dzień czeka na przeliczenie.',
    missing: { meals: 'Brakuje posiłków, więc nie ma bilansu.', watch: 'Brakuje danych z zegarka, więc nie ma bilansu.' },
    missingBoth: 'Brakuje posiłków i danych z zegarka, więc nie ma bilansu.',
    run: ' Najdłuższy bieg: ',
    days: count => `${count}${space}${count === 1 ? 'dzień' : 'dni'}`,
    filtered: {
      deficit: 'Deficyt',
      surplus: 'Nadwyżka',
      longRuns: 'Bieg ponad 15 km',
      gaps: 'Brakuje danych',
    },
  },
  en: {
    intro: 'Every day is two small stacks.',
    and: ' and ',
    balance: (balance, amount) =>
      balance === 0 ? 'Exactly balanced.' : balance < 0 ? `A deficit of ${amount}.` : `A surplus of ${amount}.`,
    current: 'The day is not over yet.',
    pending: 'The day is waiting to be calculated.',
    missing: { meals: 'Meals are missing, so there is no balance.', watch: 'Watch data is missing, so there is no balance.' },
    missingBoth: 'Meals and watch data are missing, so there is no balance.',
    run: ' Longest run: ',
    days: count => `${count}${space}${count === 1 ? 'day' : 'days'}`,
    filtered: {
      deficit: 'Deficit',
      surplus: 'Surplus',
      longRuns: 'A run over 15 km',
      gaps: 'Missing data',
    },
  },
}
