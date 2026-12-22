/** The usual scale, the same on every day, so days can be compared with each other: 8 kcal per pixel. */
const usualPixelsPerKcal = 0.125
const tallestStack = 500

/** A lower block cannot hold a line of text, so its label goes below the stack instead. */
const lowestLabelledBlock = 24
const lineHeight = 20

export interface StackScale {
  pixelsPerKcal: number
  /** How much shorter than usual the stacks are, from 0 to 1. */
  shrunkBy: number
}

/**
 * One scale for both stacks. Heights are always exactly proportional to energy:
 * a day that would be too tall shrinks as a whole, and the screen says so.
 */
export function stackScale(eatenKcal: number, burnedKcal: number): StackScale {
  const tallest = Math.max(eatenKcal, burnedKcal) * usualPixelsPerKcal
  const shrink = tallest > tallestStack ? tallestStack / tallest : 1
  return { pixelsPerKcal: usualPixelsPerKcal * shrink, shrunkBy: 1 - shrink }
}

export function blockHeight(kcal: number, { pixelsPerKcal }: StackScale): number {
  return kcal * pixelsPerKcal
}

export function fitsLabel(kcal: number, scale: StackScale): boolean {
  return blockHeight(kcal, scale) >= lowestLabelledBlock
}

/** How many lines of a long name fit in the block. */
export function labelLines(kcal: number, scale: StackScale): number {
  return Math.max(1, Math.floor((blockHeight(kcal, scale) - 4) / lineHeight))
}
