import type { Estimate } from '../../api/races'

/** Everything is in percent of the width and height of the chart, so it stretches to any size. */
export interface RaceChart {
  /** The most likely store, and the same line from where it runs low. */
  store: string
  low: string | null
  band: string
  gels: { left: number; top: number }[]
  lowLeft: number | null
  /** The store line where it runs low. */
  lowTop: number
  startTop: number
  finishTop: number
  /** Where the store is empty. */
  bottom: number
}

/** Room above the store line for its labels. */
const storeTop = 12

/** Without a profile below it, the store gets the whole height. */
export function raceChart(estimate: Estimate, kilometers: number, hasProfile: boolean): RaceChart {
  const bottom = hasProfile ? 60 : 90
  const { store, runsLow, gelsAt } = estimate
  const highest = Math.max(...store.high, 1)
  const last = store.value.length - 1
  const top = (grams: number) => bottom - (grams / highest) * (bottom - storeTop)
  const point = (grams: number, index: number) => `${round((index / last) * 100)} ${round(top(grams))}`
  const left = (kilometer: number) => round((kilometer / kilometers) * 100)

  const lowLeft = runsLow && left(runsLow.kilometer)
  const firstLow = lowLeft === null ? last : Math.min(last, Math.round((lowLeft / 100) * last))

  return {
    store: line(store.value.map(point)),
    low: lowLeft === null || firstLow === last ? null : line(store.value.map(point).slice(firstLow)),
    band: `${line([...store.high.map(point), ...store.low.map(point).reverse()])}Z`,
    gels: gelsAt.map(kilometer => {
      // The marker sits at the top of the step that the gel makes.
      const index = Math.min(last, Math.ceil((kilometer / kilometers) * last))
      return { left: left(kilometer), top: round(top(store.value[index])) }
    }),
    lowLeft,
    lowTop: round(top(store.value[firstLow])),
    startTop: round(top(store.high[0])),
    // The label is wide on a phone, and the band is higher where the label begins.
    finishTop: round(top(store.high[Math.round(last * 0.7)])),
    bottom,
  }
}

/** The filled shape of the route between two heights of the chart. */
export function profileArea(heights: number[], top: number, bottom: number): string {
  const low = Math.min(...heights)
  // A flat route stays flat instead of its small bumps filling the chart.
  const span = Math.max(Math.max(...heights) - low, 100)
  const floor = bottom - (bottom - top) * 0.15
  const points = heights.map(
    (height, index) =>
      `${round((index / (heights.length - 1)) * 100)} ${round(floor - ((height - low) / span) * (floor - top))}`,
  )
  return `M0 ${bottom}L${points.join('L')}L100 ${bottom}Z`
}

/** Marks at round distances, few enough to fit a phone. */
export function kilometerMarks(kilometers: number): number[] {
  const step = [1, 2, 5, 10, 20, 50].find(size => kilometers / size <= 5.5) ?? 50
  return Array.from({ length: Math.floor(kilometers / step) + 1 }, (_, index) => index * step)
}

function line(points: string[]): string {
  return `M${points.join('L')}`
}

function round(value: number): number {
  return Math.round(value * 100) / 100
}
