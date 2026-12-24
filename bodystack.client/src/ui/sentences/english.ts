import type { Workout } from '../../api/contract'
import type { Wording } from './wording'

const weekdays = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']

const months = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
]

const countWords = ['', 'one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight', 'nine', 'ten']

const workoutNames: Record<string, string> = {
  running: 'run',
  trail_running: 'trail run',
  cycling: 'ride',
  walking: 'walk',
  hiking: 'hike',
  swimming: 'swim',
  open_water_swimming: 'swim',
  gym: 'gym session',
  yoga: 'yoga session',
}

function countWord(count: number): string {
  return countWords[count] ?? String(count)
}

function capitalise(text: string): string {
  return text.charAt(0).toUpperCase() + text.slice(1)
}

function list(items: string[]): string {
  if (items.length < 2) return items.join('')
  return `${items.slice(0, -1).join(', ')} and ${items[items.length - 1]}`
}

function oneWorkout(workout: Workout, amount: string, distance: string | null): string {
  const name = workoutNames[workout.type] ?? 'workout'
  return `the ${distance ? `${distance} ` : ''}${name} alone burned ${amount}`
}

export const english: Wording = {
  eaten: () => 'eaten',
  burned: () => 'burned',
  sleep: duration => `${duration} of sleep`,

  pastDay: (weekday, phrases) => `${weekdays[weekday]} came to ${list(phrases)}.`,
  nothingRecorded: weekday =>
    `Nothing was logged in Fitatu on ${weekdays[weekday]} and the watch sent no data, so there is no balance.`,
  noDataAtAll: weekday => `There is no data for ${weekdays[weekday]}.`,
  missing: side =>
    side === 'meals'
      ? 'No meals were logged in Fitatu, so there is no balance.'
      : 'The watch sent no data, so there is no balance.',
  missingBoth: 'No meals were logged in Fitatu and the watch sent no data, so there is no balance.',
  cause: (side, reason) => {
    const service = side === 'meals' ? 'Fitatu' : 'Suunto'
    if (reason === 'expired') return `The ${service} connection has expired.`
    if (reason === 'disconnected') return `${service} is not connected.`
    return side === 'meals' ? 'No meals were logged in Fitatu.' : 'The watch sent no data.'
  },
  open: (side, reason) => {
    if (reason === 'early') return 'The eaten calories were fetched before the day ended, so some may be missing.'
    if (side === 'meals') {
      if (reason === 'expired') return 'Some meals may be missing, because the Fitatu connection has expired.'
      return reason === 'waiting'
        ? 'The meals from Fitatu are still on their way.'
        : 'The meals from Fitatu could not be fetched.'
    }
    if (reason === 'expired') return 'The Suunto connection has expired.'
    return reason === 'waiting'
      ? 'The data from the watch is still on its way.'
      : 'The data from the watch could not be fetched.'
  },
  waitingForIntervals: 'The data from intervals.icu is still on its way.',
  balanceLater: 'The balance will follow.',
  noBalance: 'That is why there is no balance.',
  noSleep: 'There is no sleep data.',

  result: (balance, amount, workouts) => {
    const result =
      balance === 0
        ? 'The day came out exactly even'
        : balance < 0
          ? `The day ended ${amount} short`
          : `The day ended with a surplus of ${amount}`
    return workouts ? `${result}, and ${workouts}.` : `${result}.`
  },
  workoutsUsed: (workouts, amount, distance) =>
    workouts.length === 1
      ? oneWorkout(workouts[0], amount, distance)
      : `${countWord(workouts.length)} workouts together burned ${amount}`,
  workoutsWithoutKcal: count =>
    `${capitalise(countWord(count))} ${count === 1 ? 'workout has' : 'workouts have'} no calories recorded.`,

  currentDay: (time, energy, sleep) =>
    `${time ? `At ${time}, today` : 'Today'} stands at ${list(energy)}${sleep ? `, after ${sleep}` : ''}.`,
  notYet: side =>
    side === 'meals'
      ? 'Nothing has been logged in Fitatu yet.'
      : 'The watch has not sent any data yet.',
  nothingYet: time =>
    `${time ? `As of ${time} today` : 'So far today'}, there are no meals in Fitatu and no data from the watch.`,
  stillGoing: 'The day is not over yet.',

  future: 'This day is still to come.',
  futureMeals: phrase => `Fitatu already has ${phrase} logged.`,

  monthAverage: (month, isFinished, eaten, burned) =>
    `${months[month]} ${isFinished ? 'averaged' : 'is averaging'} ${eaten} and ${burned} a day.`,
  monthBalance: (isFinished, amount) =>
    isFinished
      ? `The balance for the whole month was ${amount}.`
      : `The balance since the 1st is ${amount}.`,
  monthWithoutAverage: (month, isFinished) =>
    isFinished
      ? `${months[month]} had no complete days, so there are no averages and no balance.`
      : `${months[month]} has no complete days yet, so there are no averages and no balance.`,
  incompleteDays: count =>
    `${capitalise(countWord(count))} ${count === 1 ? 'day is' : 'days are'} incomplete.`,
  pendingDays: count =>
    `${capitalise(countWord(count))} ${count === 1 ? 'day is' : 'days are'} waiting to be calculated.`,
}
