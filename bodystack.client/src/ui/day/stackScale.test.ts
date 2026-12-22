import { describe, expect, it } from 'vitest'
import { days } from '../preview/fixtures'
import { blockHeight, fitsLabel, labelLines, stackScale } from './stackScale'

describe('stackScale', () => {
  it('uses the same scale on ordinary days, so they can be compared', () => {
    expect(stackScale(2640, 3310)).toEqual(stackScale(520, 857))
    expect(stackScale(2640, 3310).shrunkBy).toBe(0)
  })

  it('shrinks a day that would be too tall and says by how much', () => {
    const scale = stackScale(2795, 6100)

    expect(blockHeight(6100, scale)).toBeCloseTo(500)
    expect(scale.shrunkBy).toBeCloseTo(1 - 4000 / 6100)
  })

  it('works when there is nothing to show', () => {
    expect(stackScale(0, 0).shrunkBy).toBe(0)
  })
})

describe('blockHeight', () => {
  it.each([15, 240, 4000])('is exactly proportional for %i kcal', kcal => {
    const scale = stackScale(2795, 6100)

    expect(blockHeight(kcal * 2, scale)).toBeCloseTo(blockHeight(kcal, scale) * 2)
  })

  it('makes the lower stack and the difference as tall as the other stack', () => {
    const { eaten, burned, balance } = days.deficit
    const scale = stackScale(eaten!.kcal, burned!.kcal)

    expect(blockHeight(eaten!.kcal, scale) + blockHeight(-balance!, scale)).toBeCloseTo(
      blockHeight(burned!.kcal, scale),
    )
  })
})

describe('labels', () => {
  const scale = stackScale(2640, 3310)

  it('leaves blocks that are too low without a label', () => {
    expect(fitsLabel(15, scale)).toBe(false)
    expect(fitsLabel(240, scale)).toBe(true)
  })

  it('gives long names more lines in taller blocks', () => {
    expect(labelLines(240, scale)).toBe(1)
    expect(labelLines(780, scale)).toBe(4)
  })
})
