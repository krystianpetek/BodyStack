import { describe, expect, it } from 'vitest'
import { month, months } from '../preview/fixtures'
import { monthChart } from './monthChart'

describe('monthChart', () => {
  it('starts every bar where the previous day ended', () => {
    const { days } = monthChart(months.usual.days)

    days.slice(1).forEach((day, index) => expect(day.start).toBeCloseTo(days[index].end))
  })

  it('puts the lowest and the highest balance at the ends of the axis', () => {
    const { days, ticks } = monthChart(month('2026-11', { balances: [-300, 900, -200] }).days)
    const zero = ticks.find(tick => tick.value === 0)!.position

    expect(zero).toBeCloseTo(300 / 900)
    expect(days.map(day => day.end)).toEqual([0, 1, expect.closeTo(700 / 900)])
  })

  it('keeps the level on days without a balance', () => {
    const { days } = monthChart(month('2026-11', { balances: [400, null, 100], pending: [3] }).days)

    expect(days.map(day => day.kind)).toEqual(['surplus', 'incomplete', 'pending'])
    expect(days[1].start).toBe(days[1].end)
    expect(days[2].end).toBe(days[0].end)
  })

  it('tells apart today, days to come and a balance of zero', () => {
    const { days } = monthChart(month('2026-12', { balances: [0, null, null], currentDay: 2 }).days)

    expect(days.map(day => day.kind)).toEqual(['even', 'current', 'future'])
  })

  it.each(Object.entries(months))('keeps bars and a few round ticks inside the axis: %s', (_name, view) => {
    const { days, ticks } = monthChart(view.days)
    const positions = [...days.flatMap(day => [day.start, day.end]), ...ticks.map(tick => tick.position)]

    positions.forEach(position => {
      expect(position).toBeGreaterThanOrEqual(-1e-9)
      expect(position).toBeLessThanOrEqual(1 + 1e-9)
    })
    expect(ticks.length).toBeLessThanOrEqual(5)
    expect(ticks.some(tick => tick.value === 0)).toBe(true)
  })

  it('does not make tiny balances look dramatic', () => {
    const { days } = monthChart(month('2026-11', { balances: [5] }).days)

    expect(days[0].end - days[0].start).toBeCloseTo(0.01)
  })
})
