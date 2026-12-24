import type { Connection, DayView, MissingSide, Workout } from '../../api/contract'
import { missingReason } from '../day/missingReason'
import { mayGetSleep, openSides, waitsForIntervals, type OpenReason } from '../day/openSides'
import { clockTime, parseDate } from '../shared/dates'
import { createFormat, type Format, type Language } from '../texts/format'
import { placeholder, wordings, type PhraseKey, type Sentence } from './sentence'
import type { Wording } from './wording'

/** Describes a day with ready-made templates. The same data always gives the same sentence. */
export function daySentence(day: DayView, language: Language, connections: Connection[] = []): Sentence {
  const wording = wordings[language]
  const format = createFormat(language)

  const phrases: Sentence['phrases'] = {}
  if (day.eaten) phrases.eaten = `${format.kcal(day.eaten.kcal)} ${wording.eaten(day.eaten.kcal)}`
  if (day.burned) phrases.burned = `${format.kcal(day.burned.kcal)} ${wording.burned(day.burned.kcal)}`
  if (day.sleep) phrases.sleep = wording.sleep(format.duration(day.sleep.seconds))

  const clauses = {
    complete: completeDay,
    incomplete: incompleteDay,
    current: currentDay,
    future: futureDay,
  }[day.state]({ day, connections, wording, format, phrases })

  if (day.state === 'future' && day.eaten) phrases.eaten = format.kcal(day.eaten.kcal)

  return { template: clauses.filter(Boolean).join(' '), phrases }
}

interface Context {
  day: DayView
  connections: Connection[]
  wording: Wording
  format: Format
  phrases: Sentence['phrases']
}

type Clauses = (string | false | null)[]

function placeholders(phrases: Sentence['phrases'], keys: PhraseKey[]): string[] {
  return keys.filter(key => phrases[key]).map(placeholder)
}

function completeDay({ day, wording, format, phrases }: Context): Clauses {
  const balance = day.balance ?? 0
  const workouts = day.burned?.workouts ?? []
  const withKcal = workouts.filter(workout => workout.kcal > 0)
  const withoutKcal = workouts.length - withKcal.length

  return [
    wording.pastDay(weekday(day), placeholders(phrases, ['eaten', 'burned', 'sleep']), firstCount(day)),
    wording.result(balance, format.kcal(Math.abs(balance)), workoutsClause(withKcal, wording, format)),
    withoutKcal > 0 && wording.workoutsWithoutKcal(withoutKcal),
    !day.sleep && wording.noSleep,
  ]
}

function workoutsClause(workouts: Workout[], wording: Wording, format: Format): string | null {
  if (workouts.length === 0) return null
  const kcal = workouts.reduce((sum, workout) => sum + workout.kcal, 0)
  const meters = workouts[0].distanceMeters
  return wording.workoutsUsed(workouts, format.kcal(kcal), meters ? format.distance(meters) : null)
}

function incompleteDay({ day, connections, wording, phrases }: Context): Clauses {
  const known = placeholders(phrases, ['eaten', 'burned', 'sleep'])
  const open = openSides(day)
  if (open.length > 0) {
    const isWaiting = open.some(({ reason }) => reason === 'waiting')
    return [
      known.length > 0 && wording.pastDay(weekday(day), known, firstCount(day)),
      ...day.missing.map(side => wording.cause(side, missingReason(side, connections))),
      ...open.map(openClause(day, wording)),
      isWaiting && day.missing.length === 0 ? wording.balanceLater : wording.noBalance,
    ]
  }

  const reasons = day.missing.map(side => missingReason(side, connections))
  const isBrokenConnection = reasons.some(reason => reason !== 'connected')
  const watchIsThere = !day.missing.includes('watch')

  if (known.length === 0 && !isBrokenConnection) return [wording.nothingRecorded(weekday(day))]

  const opening =
    known.length > 0
      ? wording.pastDay(weekday(day), known, firstCount(day))
      : wording.noDataAtAll(weekday(day))
  const noSleep = watchIsThere && !day.sleep && wording.noSleep

  if (isBrokenConnection) {
    return [
      opening,
      noSleep,
      ...day.missing.map((side, index) => wording.cause(side, reasons[index])),
      wording.noBalance,
    ]
  }
  return [
    opening,
    noSleep,
    day.missing.length > 1 ? wording.missingBoth : wording.missing(day.missing[0]),
  ]
}

function openClause(day: DayView, wording: Wording) {
  return ({ side, reason }: { side: MissingSide; reason: OpenReason }) =>
    side === 'meals' && waitsForIntervals(day) ? wording.waitingForIntervals : wording.open(side, reason)
}

function currentDay({ day, connections, wording, phrases }: Context): Clauses {
  const time = day.asOf && clockTime(day.asOf)
  const energy = placeholders(phrases, ['eaten', 'burned'])
  const sleep = day.sleep ? placeholder('sleep') : null
  const notYet = day.missing.map(side => {
    const reason = missingReason(side, connections)
    return reason === 'connected' ? wording.notYet(side) : wording.cause(side, reason)
  })

  const open = openSides(day).map(openClause(day, wording))

  if (energy.length === 0 && open.length > 0) return [...notYet, ...open, wording.stillGoing]
  if (energy.length === 0) {
    const isBrokenConnection = day.missing.some(side => missingReason(side, connections) !== 'connected')
    return [wording.nothingYet(time), ...(isBrokenConnection ? notYet : []), wording.stillGoing]
  }
  return [
    wording.currentDay(time, energy, sleep, firstCount(day)),
    !day.sleep && !day.missing.includes('watch') && !mayGetSleep(day) && wording.noSleep,
    ...notYet,
    ...open,
    wording.stillGoing,
  ]
}

function futureDay({ day, wording }: Context): Clauses {
  return [wording.future, day.eaten && wording.futureMeals(placeholder('eaten'), day.eaten.kcal)]
}

/** The number that opens the sentence. */
function firstCount({ eaten, burned }: DayView): number {
  return (eaten ?? burned)?.kcal ?? 0
}

function weekday(day: DayView): number {
  return parseDate(day.date).getUTCDay()
}
