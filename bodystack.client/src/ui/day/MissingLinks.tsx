import { Link } from 'react-router-dom'
import type { Connection, DayView } from '../../api/contract'
import { paths } from '../../app/paths'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import { missingReason, serviceOf } from './missingReason'

/** Offers to fix the connections that are the reason for missing data. */
export function MissingLinks({ day, connections }: { day: DayView; connections?: Connection[] }) {
  const { t } = useTexts()
  const broken = day.missing.flatMap(side => {
    const reason = missingReason(side, connections)
    return reason === 'connected' ? [] : [{ service: serviceOf[side], reason }]
  })
  if (broken.length === 0) return null

  return (
    <p className={shared.actions}>
      {broken.map(({ service, reason }) => (
        <Link key={service} className={shared.secondary} to={paths.connections}>
          {t(`missing.fix.${service}.${reason}`)}
        </Link>
      ))}
    </p>
  )
}
