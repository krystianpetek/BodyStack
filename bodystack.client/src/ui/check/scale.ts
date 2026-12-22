/** Turns a value into its place on an axis, from 0 to 1. */
export interface Scale {
  ticks: number[]
  at: (value: number) => number
}

const decimalSteps = [0.1, 0.2, 0.5, 1, 2, 5, 10, 20, 50, 100, 200, 500]
const minuteSteps = [5, 10, 15, 30, 60, 120, 240]

/** An axis that holds all the values and has round numbers on it, not more than `maxTicks` of them. */
export function scaleOf(values: number[], { inMinutes = false, maxTicks = 6 } = {}): Scale {
  const [low, high] = [Math.min(...values), Math.max(...values)]
  const steps = inMinutes ? minuteSteps : decimalSteps
  const countOf = (step: number) => Math.ceil(high / step) - Math.floor(low / step) + 1
  const step = steps.find(candidate => countOf(candidate) <= maxTicks) ?? steps[steps.length - 1]

  const first = Math.floor(low / step)
  const last = Math.max(Math.ceil(high / step), first + 1)
  const ticks = Array.from({ length: last - first + 1 }, (_, index) => Number(((first + index) * step).toFixed(6)))
  return { ticks, at: value => (value - first * step) / ((last - first) * step) }
}
