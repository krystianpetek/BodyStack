import { checkCauses, checkEffects, type NightQuestion } from '../api/contract'

/** "lateWorkout" is "late-workout" in an address. */
export function slugOf(name: string): string {
  return name.replace(/[A-Z]/g, letter => `-${letter.toLowerCase()}`)
}

/** Null when the address asks for something the app does not know. */
export function questionOf(causeSlug?: string, effectSlug?: string): NightQuestion | null {
  const cause = checkCauses.find(name => slugOf(name) === causeSlug)
  const effect = checkEffects.find(name => slugOf(name) === effectSlug)
  return cause && effect ? { cause, effect } : null
}
