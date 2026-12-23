import type { NightLength } from '../../api/contract'
import type { useTexts } from '../texts'

/** The length of a night, with its source when it is not the watch. */
export function nightText(
  { seconds, isFromIntervals }: NightLength,
  t: ReturnType<typeof useTexts>['t'],
  format: ReturnType<typeof useTexts>['format'],
): string {
  if (seconds === null) return t('details.noData')
  const length = format.duration(seconds)
  return isFromIntervals ? t('standIn.night', { length }) : length
}
