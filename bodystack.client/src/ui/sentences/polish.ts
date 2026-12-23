import type { Workout } from '../../api/contract'
import type { Wording } from './wording'

const onWeekday = [
  'W niedzielę',
  'W poniedziałek',
  'We wtorek',
  'W środę',
  'W czwartek',
  'W piątek',
  'W sobotę',
]

const inMonth = [
  'W styczniu',
  'W lutym',
  'W marcu',
  'W kwietniu',
  'W maju',
  'W czerwcu',
  'W lipcu',
  'W sierpniu',
  'We wrześniu',
  'W październiku',
  'W listopadzie',
  'W grudniu',
]

const countWords = ['', 'jeden', 'dwa', 'trzy', 'cztery', 'pięć', 'sześć', 'siedem', 'osiem', 'dziewięć', 'dziesięć']

type Gender = 'masculine' | 'feminine' | 'neuter'

const alone: Record<Gender, string> = { masculine: 'sam', feminine: 'sama', neuter: 'samo' }
const used: Record<Gender, string> = { masculine: 'zużył', feminine: 'zużyła', neuter: 'zużyło' }

const workoutNames: Record<string, [name: string, gender: Gender]> = {
  running: ['bieg', 'masculine'],
  trail_running: ['bieg terenowy', 'masculine'],
  cycling: ['przejażdżka rowerowa', 'feminine'],
  walking: ['spacer', 'masculine'],
  hiking: ['wędrówka', 'feminine'],
  swimming: ['pływanie', 'neuter'],
  open_water_swimming: ['pływanie', 'neuter'],
  gym: ['trening siłowy', 'masculine'],
  yoga: ['joga', 'feminine'],
}

const plural = new Intl.PluralRules('pl')

function countWord(count: number): string {
  return countWords[count] ?? String(count)
}

/** Picks the form for 1, for 2–4 and for 5 or more. */
function byCount(count: number, one: string, few: string, many: string): string {
  const form = plural.select(count)
  return form === 'one' ? one : form === 'few' ? few : many
}

function were(count: number): string {
  return byCount(count, 'była', 'były', 'było')
}

function are(count: number): string {
  return byCount(count, 'jest', 'są', 'jest')
}

function capitalise(text: string): string {
  return text.charAt(0).toUpperCase() + text.slice(1)
}

function list(items: string[]): string {
  if (items.length < 2) return items.join('')
  return `${items.slice(0, -1).join(', ')} i ${items[items.length - 1]}`
}

function oneWorkout(workout: Workout, amount: string, distance: string | null): string {
  const [name, gender] = workoutNames[workout.type] ?? ['trening', 'masculine']
  const length = distance ? ` na ${distance}` : ''
  return `${alone[gender]} ${name}${length} ${used[gender]} ${amount}`
}

function today(time: string | null): string {
  return time ? `Dziś do ${time}` : 'Dziś'
}

export const polish: Wording = {
  eaten: kcal => byCount(kcal, 'zjedzona', 'zjedzone', 'zjedzonych'),
  burned: kcal => byCount(kcal, 'spalona', 'spalone', 'spalonych'),
  sleep: duration => `${duration} snu`,

  pastDay: (weekday, phrases, firstCount) =>
    `${onWeekday[weekday]} ${were(firstCount)} ${list(phrases)}.`,
  nothingRecorded: weekday =>
    `${onWeekday[weekday]} w Fitatu nic nie zapisano, a zegarek nic nie przysłał, więc bilansu nie ma.`,
  noDataAtAll: weekday => `${onWeekday[weekday]} nie ma żadnych danych.`,
  missing: side =>
    side === 'meals'
      ? 'Posiłków w Fitatu brakuje, więc bilansu nie ma.'
      : 'Danych z zegarka brakuje, więc bilansu nie ma.',
  missingBoth: 'Posiłków w Fitatu i danych z zegarka brakuje, więc bilansu nie ma.',
  cause: (side, reason) => {
    const service = side === 'meals' ? 'Fitatu' : 'Suunto'
    if (reason === 'expired') return `Połączenie z ${service} wygasło.`
    if (reason === 'disconnected') return `${service} nie jest połączone.`
    return side === 'meals' ? 'Posiłków w Fitatu brakuje.' : 'Danych z zegarka brakuje.'
  },
  open: (side, reason) => {
    if (reason === 'early') return 'Zjedzone kalorie pobrano, zanim dzień się skończył, więc mogą być niepełne.'
    if (side === 'meals') {
      if (reason === 'expired') return 'Posiłki mogą być niepełne, bo połączenie z Fitatu wygasło.'
      return reason === 'waiting' ? 'Na posiłki z Fitatu jeszcze czekamy.' : 'Posiłków z Fitatu nie udało się pobrać.'
    }
    if (reason === 'expired') return 'Połączenie z Suunto wygasło.'
    return reason === 'waiting' ? 'Na dane z zegarka jeszcze czekamy.' : 'Danych z zegarka nie udało się pobrać.'
  },
  waitingForIntervals: 'Na dane z intervals.icu jeszcze czekamy.',
  balanceLater: 'Bilans pojawi się potem.',
  noBalance: 'Dlatego bilansu nie ma.',
  noSleep: 'Danych o śnie brakuje.',

  result: (balance, amount, workouts) => {
    const result =
      balance === 0
        ? 'Bilans wyszedł na zero'
        : balance < 0
          ? `Zabrakło ${amount}`
          : `Dzień skończył się nadwyżką ${amount}`
    return workouts ? `${result}, a ${workouts}.` : `${result}.`
  },
  workoutsUsed: (workouts, amount, distance) => {
    if (workouts.length === 1) return oneWorkout(workouts[0], amount, distance)
    const count = workouts.length
    return `${countWord(count)} ${byCount(count, '', 'treningi zużyły', 'treningów zużyło')} razem ${amount}`
  },
  workoutsWithoutKcal: count =>
    `${capitalise(countWord(count))} ${byCount(count, 'trening nie ma', 'treningi nie mają', 'treningów nie ma')} zapisanych kalorii.`,

  currentDay: (time, energy, sleep, firstCount) =>
    [`${today(time)} ${are(firstCount)} ${list(energy)}.`, sleep && `Za Tobą ${sleep}.`].filter(Boolean).join(' '),
  notYet: side =>
    side === 'meals' ? 'Posiłków w Fitatu jeszcze nie ma.' : 'Danych z zegarka jeszcze nie ma.',
  nothingYet: time => `${today(time)} nie ma jeszcze ani posiłków w Fitatu, ani danych z zegarka.`,
  stillGoing: 'Dzień jeszcze trwa.',

  future: 'Ten dzień dopiero nadejdzie.',
  futureMeals: (phrase, kcal) =>
    `W Fitatu ${are(kcal)} już ${byCount(kcal, 'wpisana', 'wpisane', 'wpisanych')} ${phrase}.`,

  monthAverage: (month, isFinished, eaten, burned, eatenKcal) =>
    `${inMonth[month]} średnio dziennie ${isFinished ? were(eatenKcal) : are(eatenKcal)} ${eaten} i ${burned}.`,
  monthBalance: (isFinished, amount) =>
    isFinished ? `Bilans całego miesiąca to ${amount}.` : `Od pierwszego bilans to ${amount}.`,
  monthWithoutAverage: (month, isFinished) =>
    isFinished
      ? `${inMonth[month]} nie ma ani jednego pełnego dnia, więc nie ma też średnich ani bilansu.`
      : `${inMonth[month]} nie ma jeszcze pełnego dnia, więc nie ma też średnich ani bilansu.`,
  incompleteDays: count =>
    `${capitalise(countWord(count))} ${byCount(count, 'dzień jest niepełny', 'dni są niepełne', 'dni jest niepełnych')}.`,
  pendingDays: count =>
    `${capitalise(countWord(count))} ${byCount(count, 'dzień czeka', 'dni czekają', 'dni czeka')} na przeliczenie.`,
}
