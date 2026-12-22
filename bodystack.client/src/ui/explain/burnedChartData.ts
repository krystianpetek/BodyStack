import type { Burned } from '../../api/contract'

/** Everything is drawn in seconds since the day began, and in kcal per ten minutes. So equal areas mean equal energy. */
const tenMinutes = 600
const wholeDay = 24 * 3600

export interface Bar {
  at: number
  seconds: number
  /** The part that counts as daily movement. */
  outside: number
  /** The part that a workout already covers. */
  during: number
}

export interface Span {
  at: number
  seconds: number
}

export interface WorkoutBlock extends Span {
  id: string
  height: number
}

export interface BurnedChartData {
  /** Length of the whole day, which is 23 or 25 hours when the clocks change. */
  seconds: number
  bars: Bar[]
  workouts: WorkoutBlock[]
  /** The time for which resting energy counts, and how much of it. */
  resting: Span[]
  restingHeight: number
  /** The highest bar or block. */
  peak: number
  ticks: { at: number; hour: number }[]
}

export function burnedChart(burned: Burned): BurnedChartData {
  const from = new Date(burned.from).getTime()
  const passed = (new Date(burned.to).getTime() - from) / 1000

  // How much longer the day is than its clock says.
  const clockChange = passed - (clockOf(burned.to) - clockOf(burned.from)) / 1000
  const seconds = Math.max(passed, wholeDay + clockChange)

  const bars = burned.samples.map(({ at, seconds: length, kcal, duringWorkouts }) => {
    const perTenMinutes = tenMinutes / length
    return {
      at,
      seconds: length,
      outside: (kcal - duringWorkouts) * perTenMinutes,
      during: duringWorkouts * perTenMinutes,
    }
  })

  const workouts = burned.workouts
    .filter(workout => workout.kcal > 0)
    .map(workout => {
      const start = (new Date(workout.startTime).getTime() - from) / 1000
      const at = Math.max(0, start)
      const length = Math.min(passed, start + workout.durationSeconds) - at
      return { id: workout.id, at, seconds: length, height: (workout.kcal * tenMinutes) / length }
    })

  return {
    seconds,
    bars,
    workouts,
    resting: gapsBetween(workouts, passed),
    restingHeight: (burned.restingPerDay * tenMinutes) / wholeDay,
    peak: Math.max(1, ...bars.map(bar => bar.outside + bar.during), ...workouts.map(workout => workout.height)),
    ticks: [0, 6, 12, 18, 24].map(hour => ({ hour, at: hour * 3600 + (hour > 0 ? clockChange : 0) })),
  }
}

/** What the clock on the wall shows, as if it were UTC. */
function clockOf(isoTime: string): number {
  return new Date(`${isoTime.slice(0, 19)}Z`).getTime()
}

function gapsBetween(spans: Span[], end: number): Span[] {
  const gaps: Span[] = []
  let reached = 0
  for (const span of [...spans].sort((a, b) => a.at - b.at)) {
    if (span.at > reached) gaps.push({ at: reached, seconds: span.at - reached })
    reached = Math.max(reached, span.at + span.seconds)
  }
  if (end > reached) gaps.push({ at: reached, seconds: end - reached })
  return gaps
}
