import { Navigate, useLocation, useParams } from 'react-router-dom'
import { DayPage } from '../ui/day/DayPage'
import { numberIn } from '../ui/explain/numbers'
import { isDate } from '../ui/shared/dates'
import { useTexts } from '../ui/texts'
import { BeforeDemo } from './BeforeDemo'
import { firstMonthOf } from './demoRange'
import { NotFound } from './NotFound'
import { paths } from './paths'
import { toLoadable, useConnections, useDay } from './queries'
import { usePageTitle } from './usePageTitle'
import { useSignedInAccount } from './useSignedInAccount'

/** `/days` is always today, so an app left open overnight moves on to the new day. */
export function DayScreen() {
  const account = useSignedInAccount()
  const { date } = useParams()
  const { search } = useLocation()
  const firstMonth = firstMonthOf(account)

  if (date === undefined) return <Day date={account.today} />
  if (date === account.today) return <Navigate to={paths.days + search} replace />
  if (!isDate(date)) return <NotFound />
  if (firstMonth && date < firstMonth) return <BeforeDemo firstMonth={firstMonth} />
  return <Day date={date} />
}

function Day({ date }: { date: string }) {
  const { t, format } = useTexts()
  const number = numberIn(useLocation().search)
  const account = useSignedInAccount()
  const firstMonth = firstMonthOf(account)
  const day = useDay(date)
  const isMissingData = day.data !== undefined && day.data.missing.length > 0
  const connections = useConnections(isMissingData && !account.isDemo)
  usePageTitle(number ? `${t(`explain.numbers.${number}`)}, ${format.fullDay(date)}` : format.fullDay(date))

  return (
    <DayPage
      date={date}
      day={toLoadable(day)}
      firstDate={firstMonth && `${firstMonth}-01`}
      lastDate={account.today}
      connections={connections.data}
      number={number}
    />
  )
}
