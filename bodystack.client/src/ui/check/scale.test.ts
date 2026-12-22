import { describe, expect, it } from 'vitest'
import { scaleOf } from './scale'

describe('scaleOf', () => {
  it('holds every value between round numbers', () => {
    const { ticks, at } = scaleOf([72.31, 75.6])

    expect(ticks).toEqual([72, 73, 74, 75, 76])
    expect(at(72)).toBe(0)
    expect(at(74)).toBe(0.5)
    expect(at(76)).toBe(1)
  })

  it('counts time in quarters, halves and whole hours', () => {
    expect(scaleOf([341, 598], { inMinutes: true, maxTicks: 5 }).ticks).toEqual([240, 360, 480, 600])
  })

  it('has room even when all values are the same', () => {
    const { ticks, at } = scaleOf([70, 70])

    expect(ticks).toHaveLength(2)
    expect(at(70)).toBe(0)
  })
})
