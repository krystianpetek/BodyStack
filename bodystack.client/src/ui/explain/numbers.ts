import type { DayView } from '../../api/contract'

/** The main numbers of a day. Each has an explanation, opened by `?number=` in the address. */
export const numberNames = ['eaten', 'burned', 'sleep', 'balance'] as const

export type NumberName = (typeof numberNames)[number]

const parameter = 'number'

export function numberIn(search: string): NumberName | null {
  const value = new URLSearchParams(search).get(parameter)
  return numberNames.find(name => name === value) ?? null
}

export function searchFor(name: NumberName | null): string {
  return name ? `?${parameter}=${name}` : ''
}

export function hasNumber(day: DayView, name: NumberName): boolean {
  return day[name] !== null
}
