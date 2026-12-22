import { Navigate, useParams } from 'react-router-dom'
import { DayPage } from '../ui/day/DayPage'
import { isDate } from '../ui/shared/dates'
import { useTexts } from '../ui/texts'
import { NotFound } from './NotFound'
import { paths } from './paths'
import { toLoadable, useConnections, useDay } from './queries'
import { usePageTitle } from './usePageTitle'
import { useSignedInAccount } from './useSignedInAccount'

/** `/days` is always today, so an app left open overnight moves on to the new day. */
export function DayScreen() {
  const { today } = useSignedInAccount()
  const { date = today } = useParams()
  const isExplicitToday = useParams().date === today

  if (!isDate(date)) return <NotFound />
  if (isExplicitToday) return <Navigate to={paths.days} replace />
  return <Day date={date} />
}

function Day({ date }: { date: string }) {
  const { format } = useTexts()
  const { today, isDemo } = useSignedInAccount()
  const day = useDay(date)
  const isMissingData = day.data !== undefined && day.data.missing.length > 0
  const connections = useConnections(isMissingData && !isDemo)
  usePageTitle(format.fullDay(date))

  return <DayPage date={date} day={toLoadable(day)} lastDate={today} connections={connections.data} />
}
