import { describe, expect, it } from 'vitest'
import type { Connection, DayView } from '../../api/contract'
import { burned, day, days, eaten, workout } from '../preview/fixtures'
import type { Language } from '../texts/format'
import { daySentence } from './daySentence'
import { plainText } from './sentence'

function read(view: DayView, language: Language, connections?: Connection[]) {
  return plainText(daySentence(view, language, connections)).replaceAll('\u00a0', ' ')
}

const cases: [name: string, view: DayView, pl: string, en: string][] = [
  [
    'nothing has come yet',
    days.waiting,
    'Na posiłki z Fitatu jeszcze czekamy. Na dane z zegarka jeszcze czekamy. Bilans pojawi się potem.',
    'The meals from Fitatu are still on their way. The data from the watch is still on its way. The balance will follow.',
  ],
  [
    'waiting for the watch',
    days.waitingForWatch,
    'W poniedziałek było 2640 kcal zjedzonych. Na dane z zegarka jeszcze czekamy. Bilans pojawi się potem.',
    'Monday came to 2,640 kcal eaten. The data from the watch is still on its way. The balance will follow.',
  ],
  [
    'meals could not be fetched',
    days.mealsFailed,
    'W poniedziałek było 3310 kcal spalonych i 7 h 40 min snu. Posiłków z Fitatu nie udało się pobrać. Dlatego bilansu nie ma.',
    'Monday came to 3,310 kcal burned and 7 h 40 min of sleep. The meals from Fitatu could not be fetched. That is why there is no balance.',
  ],
  [
    'meals known only until the connection expired',
    days.mealsUpToExpiry,
    'W poniedziałek było 2640 kcal zjedzonych, 3310 kcal spalonych i 7 h 40 min snu. Posiłki mogą być niepełne, bo połączenie z Fitatu wygasło. Dlatego bilansu nie ma.',
    'Monday came to 2,640 kcal eaten, 3,310 kcal burned and 7 h 40 min of sleep. Some meals may be missing, because the Fitatu connection has expired. That is why there is no balance.',
  ],
  [
    'today, waiting for the watch',
    { ...days.currentWithoutWatch, missing: [], updates: days.waitingForWatch.updates },
    'Dziś do 10:00 jest 520 kcal zjedzonych. Na dane z zegarka jeszcze czekamy. Dzień jeszcze trwa.',
    'At 10:00, today stands at 520 kcal eaten. The data from the watch is still on its way. The day is not over yet.',
  ],
  [
    'deficit with one workout',
    days.deficit,
    'W poniedziałek było 2640 kcal zjedzonych, 3310 kcal spalonych i 7 h 40 min snu. Zabrakło 670 kcal, a sam bieg na 14,2 km zużył 980 kcal.',
    'Monday came to 2,640 kcal eaten, 3,310 kcal burned and 7 h 40 min of sleep. The day ended 670 kcal short, and the 14.2 km run alone burned 980 kcal.',
  ],
  [
    'surplus',
    days.surplus,
    'W niedzielę było 2640 kcal zjedzonych, 2310 kcal spalonych i 7 h 40 min snu. Dzień skończył się nadwyżką 330 kcal.',
    'Sunday came to 2,640 kcal eaten, 2,310 kcal burned and 7 h 40 min of sleep. The day ended with a surplus of 330 kcal.',
  ],
  [
    'balance of zero',
    days.balanced,
    'W piątek było 2640 kcal zjedzonych, 2640 kcal spalonych i 7 h 40 min snu. Bilans wyszedł na zero, a sam bieg na 6 km zużył 410 kcal.',
    'Friday came to 2,640 kcal eaten, 2,640 kcal burned and 7 h 40 min of sleep. The day came out exactly even, and the 6 km run alone burned 410 kcal.',
  ],
  [
    'current day',
    days.current,
    'Dziś do 10:00 jest 520 kcal zjedzonych i 857 kcal spalonych. Za Tobą 7 h 40 min snu. Dzień jeszcze trwa.',
    'At 10:00, today stands at 520 kcal eaten and 857 kcal burned, after 7 h 40 min of sleep. The day is not over yet.',
  ],
  [
    'current day without meals',
    days.currentWithoutMeals,
    'Dziś do 06:30 jest 501 kcal spalonych. Za Tobą 7 h 40 min snu. Posiłków w Fitatu jeszcze nie ma. Dzień jeszcze trwa.',
    'At 06:30, today stands at 501 kcal burned, after 7 h 40 min of sleep. Nothing has been logged in Fitatu yet. The day is not over yet.',
  ],
  [
    'current day without watch data',
    days.currentWithoutWatch,
    'Dziś do 10:00 jest 520 kcal zjedzonych. Danych z zegarka jeszcze nie ma. Dzień jeszcze trwa.',
    'At 10:00, today stands at 520 kcal eaten. The watch has not sent any data yet. The day is not over yet.',
  ],
  [
    'current day with nothing yet',
    days.currentWithNothing,
    'Dziś do 00:20 nie ma jeszcze ani posiłków w Fitatu, ani danych z zegarka. Dzień jeszcze trwa.',
    'As of 00:20 today, there are no meals in Fitatu and no data from the watch. The day is not over yet.',
  ],
  [
    'missing meals',
    days.withoutMeals,
    'W środę było 2280 kcal spalonych i 7 h 40 min snu. Posiłków w Fitatu brakuje, więc bilansu nie ma.',
    'Wednesday came to 2,280 kcal burned and 7 h 40 min of sleep. No meals were logged in Fitatu, so there is no balance.',
  ],
  [
    'missing watch data',
    days.withoutWatch,
    'We wtorek było 2640 kcal zjedzonych. Danych z zegarka brakuje, więc bilansu nie ma.',
    'Tuesday came to 2,640 kcal eaten. The watch sent no data, so there is no balance.',
  ],
  [
    'both missing',
    days.withNothing,
    'W środę w Fitatu nic nie zapisano, a zegarek nic nie przysłał, więc bilansu nie ma.',
    'Nothing was logged in Fitatu on Wednesday and the watch sent no data, so there is no balance.',
  ],
  ['future day', days.future, 'Ten dzień dopiero nadejdzie.', 'This day is still to come.'],
  [
    'future day with meals already entered',
    days.futureWithMeals,
    'Ten dzień dopiero nadejdzie. W Fitatu jest już wpisanych 1610 kcal.',
    'This day is still to come. Fitatu already has 1,610 kcal logged.',
  ],
  [
    'no workout',
    days.withoutWorkout,
    'W czwartek było 2640 kcal zjedzonych, 2750 kcal spalonych i 7 h 40 min snu. Zabrakło 110 kcal.',
    'Thursday came to 2,640 kcal eaten, 2,750 kcal burned and 7 h 40 min of sleep. The day ended 110 kcal short.',
  ],
  [
    'several workouts',
    days.severalWorkouts,
    'W sobotę było 2640 kcal zjedzonych, 3610 kcal spalonych i 7 h 40 min snu. Zabrakło 970 kcal, a trzy treningi zużyły razem 1410 kcal.',
    'Saturday came to 2,640 kcal eaten, 3,610 kcal burned and 7 h 40 min of sleep. The day ended 970 kcal short, and three workouts together burned 1,410 kcal.',
  ],
  [
    'workout without distance',
    days.workoutWithoutDistance,
    'W środę było 2640 kcal zjedzonych, 2650 kcal spalonych i 7 h 40 min snu. Zabrakło 10 kcal, a sam trening siłowy zużył 210 kcal.',
    'Wednesday came to 2,640 kcal eaten, 2,650 kcal burned and 7 h 40 min of sleep. The day ended 10 kcal short, and the gym session alone burned 210 kcal.',
  ],
  [
    'workout without calories',
    days.workoutWithoutKcal,
    'W niedzielę było 2640 kcal zjedzonych, 2440 kcal spalonych i 7 h 40 min snu. Dzień skończył się nadwyżką 200 kcal. Jeden trening nie ma zapisanych kalorii.',
    'Sunday came to 2,640 kcal eaten, 2,440 kcal burned and 7 h 40 min of sleep. The day ended with a surplus of 200 kcal. One workout has no calories recorded.',
  ],
  [
    'no sleep data',
    days.withoutSleep,
    'W piątek było 2640 kcal zjedzonych i 3310 kcal spalonych. Zabrakło 670 kcal, a sam bieg na 14,2 km zużył 980 kcal. Danych o śnie brakuje.',
    'Friday came to 2,640 kcal eaten and 3,310 kcal burned. The day ended 670 kcal short, and the 14.2 km run alone burned 980 kcal. There is no sleep data.',
  ],
]

describe('daySentence', () => {
  it.each(cases)('describes a day in Polish: %s', (_name, view, pl) => {
    expect(read(view, 'pl')).toBe(pl)
  })

  it.each(cases)('describes a day in English: %s', (_name, view, _pl, en) => {
    expect(read(view, 'en')).toBe(en)
  })

  it('names the broken connection instead of missing data', () => {
    const connections: Connection[] = [
      { service: 'fitatu', status: 'connected' },
      { service: 'suunto', status: 'expired' },
    ]

    expect(read(days.withoutWatch, 'pl', connections)).toBe(
      'We wtorek było 2640 kcal zjedzonych. Połączenie z Suunto wygasło. Dlatego bilansu nie ma.',
    )
    expect(read(days.withoutWatch, 'en', connections)).toBe(
      'Tuesday came to 2,640 kcal eaten. The Suunto connection has expired. That is why there is no balance.',
    )
    expect(read(days.currentWithoutWatch, 'pl', connections)).toContain('Połączenie z Suunto wygasło.')
  })

  it('gives both reasons when both connections are broken', () => {
    const connections: Connection[] = [
      { service: 'fitatu', status: 'expired' },
      { service: 'suunto', status: 'disconnected' },
    ]

    expect(read(days.withNothing, 'pl', connections)).toBe(
      'W środę nie ma żadnych danych. Połączenie z Fitatu wygasło. Suunto nie jest połączone. Dlatego bilansu nie ma.',
    )
  })

  it('uses the right Polish form for every weekday', () => {
    const openings = ['14', '15', '16', '17', '18', '19', '20'].map(number =>
      read(day({ date: `2026-12-${number}` }), 'pl').split(' było')[0],
    )

    expect(openings).toEqual([
      'W poniedziałek',
      'We wtorek',
      'W środę',
      'W czwartek',
      'W piątek',
      'W sobotę',
      'W niedzielę',
    ])
  })

  it.each([
    [2641, 'W czwartek było 2641 kcal zjedzonych i 2641 kcal spalonych.'],
    [2642, 'W czwartek były 2642 kcal zjedzone i 2642 kcal spalone.'],
    [2612, 'W czwartek było 2612 kcal zjedzonych i 2612 kcal spalonych.'],
    [1, 'W czwartek była 1 kcal zjedzona i 1 kcal spalona.'],
  ])('matches the Polish words to %i kcal', (kcal, expected) => {
    const view = day({ date: '2026-12-17', eaten: { ...eaten([]), kcal }, burned: burned(kcal, 0), sleep: null })

    expect(read(view, 'pl')).toContain(expected)
  })

  it('joins a surplus with the workout of the day', () => {
    const view = day({ eaten: { ...eaten([]), kcal: 2346 }, burned: burned(1700, 0, [workout({ kcal: 300 })]) })

    expect(read(view, 'pl')).toContain('Dzień skończył się nadwyżką 346 kcal, a sam bieg na 14,2 km zużył 300 kcal.')
    expect(read(view, 'en')).toContain('The day ended with a surplus of 346 kcal, and the 14.2 km run alone burned 300 kcal.')
  })

  it.each([
    [2, 'dwa treningi zużyły razem'],
    [4, 'cztery treningi zużyły razem'],
    [5, 'pięć treningów zużyło razem'],
    [12, '12 treningów zużyło razem'],
    [22, '22 treningi zużyły razem'],
  ])('uses the right Polish plural for %i workouts', (count, expected) => {
    const workouts = Array.from({ length: count }, (_, index) => workout({ id: String(index), kcal: 50 }))

    expect(read(day({ burned: burned(1700, 300, workouts) }), 'pl')).toContain(expected)
  })

  it.each([
    ['cycling', 'sama przejażdżka rowerowa na 14,2 km zużyła'],
    ['swimming', 'samo pływanie na 14,2 km zużyło'],
    ['curling', 'sam trening na 14,2 km zużył'],
  ])('matches the Polish verb to the workout: %s', (type, expected) => {
    expect(read(day({ burned: burned(1700, 300, [workout({ type })]) }), 'pl')).toContain(expected)
  })
})
