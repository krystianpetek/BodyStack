import { parseDate } from '../shared/dates'

export type Language = 'pl' | 'en'

const locales: Record<Language, string> = { pl: 'pl-PL', en: 'en-GB' }
const space = '\u00a0'
const minus = '\u2212'

/** Numbers, units and dates, written the way each language writes them. */
export function createFormat(language: Language) {
  const locale = locales[language]
  const date = (value: string, options: Intl.DateTimeFormatOptions) =>
    new Intl.DateTimeFormat(locale, { timeZone: 'UTC', ...options }).format(parseDate(value))

  const number = (value: number, maximumFractionDigits = 0) =>
    new Intl.NumberFormat(locale, { maximumFractionDigits }).format(value)

  /** Always with the same number of decimals, for values that are compared with each other. */
  const fixed = (value: number, digits: number) =>
    new Intl.NumberFormat(locale, { minimumFractionDigits: digits, maximumFractionDigits: digits }).format(value)

  const signed = (value: number) => {
    const sign = value < 0 ? minus : value > 0 ? '+' : ''
    return sign + number(Math.abs(value))
  }

  return {
    number,
    fixed,
    kilograms: (value: number, digits = 1) => `${fixed(value, digits)}${space}kg`,
    signed,
    kcal: (value: number) => `${number(value)}${space}kcal`,
    signedKcal: (value: number) => `${signed(value)}${space}kcal`,
    grams: (value: number) => `${number(value, value < 10 ? 1 : 0)}${space}g`,
    percent: (fraction: number) => `${number(fraction * 100)}%`,
    meters: (value: number) => `${number(value)}${space}m`,

    distance: (meters: number) =>
      meters < 1000 ? `${number(meters)}${space}m` : `${number(meters / 1000, 1)}${space}km`,

    kilometers: (value: number) => `${number(value, 1)}${space}km`,

    /** "2:05" for hours and minutes at the finish. */
    finishTime: (seconds: number) => {
      const minutes = Math.round(seconds / 60)
      return `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, '0')}`
    },

    /** "5:52" for minutes and seconds on a kilometre. */
    pace: (seconds: number) => `${Math.floor(seconds / 60)}:${String(Math.round(seconds) % 60).padStart(2, '0')}`,

    duration: (seconds: number) => {
      const totalMinutes = Math.round(seconds / 60)
      const hours = Math.floor(totalMinutes / 60)
      const minutes = totalMinutes % 60
      if (hours === 0) return `${minutes}${space}min`
      if (minutes === 0) return `${hours}${space}h`
      return `${hours}${space}h${space}${minutes}${space}min`
    },

    /** "waga, sen i treningi" */
    list: (items: string[]) => new Intl.ListFormat(locale).format(items),

    /** Seconds up to a minute, then whole minutes, never shorter than the real wait. */
    wait: (seconds: number) =>
      seconds <= 60 ? `${seconds}${space}s` : `${Math.ceil(seconds / 60)}${space}min`,

    /** "22 grudnia, 14:05", in the time zone of the browser. */
    moment: (value: string) =>
      new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' }).format(
        new Date(value),
      ),

    /** "poniedziałek, 21 grudnia" */
    fullDay: (value: string) => date(value, { weekday: 'long', day: 'numeric', month: 'long' }),
    /** "21 grudnia 2026" */
    fullDate: (value: string) => date(value, { day: 'numeric', month: 'long', year: 'numeric' }),
    /** "21.12.2026" */
    shortDate: (value: string) => date(value, { day: '2-digit', month: '2-digit', year: 'numeric' }),
    /** "21 grudnia" */
    dayAndMonth: (value: string) => date(value, { day: 'numeric', month: 'long' }),
    /** "za 3 dni", "jutro" */
    daysAway: (days: number) => new Intl.RelativeTimeFormat(locale, { numeric: 'auto' }).format(days, 'day'),
    /** "sty" */
    shortMonth: (month: string) => date(`${month}-01`, { month: 'short' }).replace('.', ''),
    /** "pon." */
    shortWeekday: (value: string) => date(value, { weekday: 'short' }),
    /** "Grudzień 2026" */
    month: (month: string) => {
      const text = date(`${month}-01`, { month: 'long', year: 'numeric' })
      return text.charAt(0).toLocaleUpperCase(locale) + text.slice(1)
    },
  }
}

export type Format = ReturnType<typeof createFormat>
