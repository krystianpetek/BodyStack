import { useTexts } from '../texts'

/** How many days have their eaten calories from intervals.icu, because Fitatu could not give them. */
export function EatenElsewhere({ days }: { days: number }) {
  const { t, format } = useTexts()
  return days > 0 ? <p>{t('standIn.days', { days: format.number(days) })}</p> : null
}
