import { useMutation } from '@tanstack/react-query'
import { Navigate, useParams } from 'react-router-dom'
import { getMonthCsv } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import { MonthPage } from '../ui/month/MonthPage'
import { isMonth } from '../ui/shared/dates'
import { useTexts } from '../ui/texts'
import { NotFound } from './NotFound'
import { paths } from './paths'
import { toLoadable, useMonth } from './queries'
import { saveFile } from './saveFile'
import { usePageTitle } from './usePageTitle'
import { useSignedInAccount } from './useSignedInAccount'
import { useRecalculation } from './useRecalculation'

/** `/months` is always the current month. */
export function MonthScreen() {
  const currentMonth = useSignedInAccount().today.slice(0, 7)
  const { month = currentMonth } = useParams()
  const isExplicitCurrent = useParams().month === currentMonth

  if (!isMonth(month)) return <NotFound />
  if (isExplicitCurrent) return <Navigate to={paths.months} replace />
  return <Month month={month} currentMonth={currentMonth} />
}

function Month({ month, currentMonth }: { month: string; currentMonth: string }) {
  const { format } = useTexts()
  const { isDemo } = useSignedInAccount()
  const view = useMonth(month)
  const { recalculation, recalculate } = useRecalculation(month)
  const csv = useMutation({
    mutationFn: getMonthCsv,
    onSuccess: (file, requestedMonth) => saveFile(file, `bodystack-${requestedMonth}.csv`),
  })
  usePageTitle(format.month(month))

  return (
    <MonthPage
      month={month}
      view={toLoadable(view)}
      lastMonth={currentMonth}
      isDemo={isDemo}
      recalculation={recalculation}
      onRecalculate={() => {
        csv.reset()
        recalculate()
      }}
      onDownloadCsv={() => csv.mutate(month)}
      csvProblem={csv.error && csv.variables === month ? problemOf(csv.error) : null}
    />
  )
}
