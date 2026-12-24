import type { DayView, MissingSide } from '../../api/contract'

/**
 * Why a side of the day is not known yet, which is something else than missing:
 * it is on its way ('waiting'), it could not be fetched ('failed'), or it is only known up to the moment when the
 * connection stopped working ('expired'), or up to when intervals.icu was last asked ('early').
 */
export type OpenReason = 'waiting' | 'failed' | 'expired' | 'early'

/** Whether eaten calories may still come from intervals.icu, which stands in for Fitatu. */
export function waitsForIntervals({ eaten, updates }: DayView): boolean {
  return eaten?.source !== 'fitatu' && updates.checking.includes('intervals') && !updates.checking.includes('meals')
}

function reasonOf(day: DayView, side: MissingSide): OpenReason | null {
  const { updates } = day
  if (updates.checking.includes(side) || (side === 'meals' && waitsForIntervals(day))) return 'waiting'
  if (side === 'meals' && day.eaten?.source === 'intervals') return 'early'
  if (updates.failed.includes(side)) return 'failed'
  return updates.expired.includes(side) ? 'expired' : null
}

/** Null when the side is there, or when it is known to be missing. */
export function openReason(day: DayView, side: MissingSide): OpenReason | null {
  const isThere = (side === 'meals' ? day.eaten : day.burned) !== null
  return isThere || day.state === 'future' || day.missing.includes(side) ? null : reasonOf(day, side)
}

/** The sides that keep the day from being whole, each with its reason. */
export function openSides(day: DayView): { side: MissingSide; reason: OpenReason }[] {
  const absent = sides(side => openReason(day, side))
  if (absent.length > 0 || day.state !== 'incomplete' || day.missing.length > 0) return absent

  // Both sides are there, but more may have been entered before the day ended.
  return sides(side => reasonOf(day, side))
}

function sides(reason: (side: MissingSide) => OpenReason | null) {
  return (['meals', 'watch'] as const).flatMap(side => {
    const why = reason(side)
    return why ? [{ side, reason: why }] : []
  })
}

/** Whether newer watch data may still bring sleep that is not there. */
export function mayGetSleep(day: DayView): boolean {
  return day.sleep === null && reasonOf(day, 'watch') !== null
}

/** Leaves out the nights nobody knows about yet. */
export function knownNights(day: DayView): DayView['recentNights'] {
  return reasonOf(day, 'watch') ? day.recentNights.filter(night => night.seconds !== null) : day.recentNights
}
