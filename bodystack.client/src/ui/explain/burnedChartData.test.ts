import { describe, expect, it } from 'vitest'
import { days } from '../preview/fixtures'
import { burnedChart } from './burnedChartData'

const tenMinutes = 600
const burned = days.deficit.burned!

describe('burnedChart', () => {
  it('draws the same energy as the same area', () => {
    const { bars, workouts, resting, restingHeight } = burnedChart(burned)
    const energy = (parts: { seconds: number; height: number }[]) =>
      Math.round(parts.reduce((sum, { seconds, height }) => sum + (seconds * height) / tenMinutes, 0))

    expect(energy(bars.map(({ seconds, outside }) => ({ seconds, height: outside })))).toBe(burned.dailyMovement)
    expect(energy(bars.map(({ seconds, during }) => ({ seconds, height: during })))).toBe(burned.overlap)
    expect(energy(workouts)).toBe(burned.inWorkouts)
    expect(energy(resting.map(({ seconds }) => ({ seconds, height: restingHeight })))).toBe(burned.resting)
  })

  it('leaves room for the rest of the current day', () => {
    const { seconds, resting } = burnedChart(days.current.burned!)

    expect(seconds).toBe(24 * 3600)
    expect(resting).toEqual([{ at: 0, seconds: 10 * 3600 }])
  })

  it('keeps only the part of a workout that belongs to the day', () => {
    const [workout] = burnedChart(days.workoutPastMidnight.burned!).workouts

    expect(workout.at + workout.seconds).toBe(24 * 3600)
  })

  it.each([
    ['spring', '2026-03-29T00:00:00+01:00', '2026-03-30T00:00:00+02:00', 23, 5],
    ['autumn', '2026-10-25T00:00:00+02:00', '2026-10-26T00:00:00+01:00', 25, 7],
  ])('puts six in the morning in its place when the clocks change in %s', (_, from, to, length, six) => {
    const { seconds, ticks } = burnedChart({ ...burned, workouts: [], from, to })

    expect(seconds).toBe(length * 3600)
    expect(ticks[1]).toEqual({ hour: 6, at: six * 3600 })
    expect(ticks[4].at).toBe(seconds)
  })
})
