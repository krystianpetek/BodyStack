import { useMutation } from '@tanstack/react-query'
import { Navigate, useParams } from 'react-router-dom'
import { getMonthCsv } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import { MonthPage } from '../ui/month/MonthPage'
import { isMonth } from '../ui/shared/dates'
import { useTexts } from '../ui/texts'
import { BeforeDemo } from './BeforeDemo'
import { firstMonthOf } from './demoRange'
import { NotFound } from './NotFound'
import { paths } from './paths'
import { toLoadable, useMonth } from './queries'
import { saveFile } from './saveFile'
import { usePageTitle } from './usePageTitle'
import { useSignedInAccount } from './useSignedInAccount'
import { useRecalculation } from './useRecalculation'

/** `/months` is always the current month. */
export function MonthScreen() {
  const account = useSignedInAccount()
  const { month } = useParams()
  const currentMonth = account.today.slice(0, 7)
  const firstMonth = firstMonthOf(account)

  if (month === undefined) return <Month month={currentMonth} />
  if (month === currentMonth) return <Navigate to={paths.months} replace />
  if (!isMonth(month)) return <NotFound />
  if (firstMonth && month < firstMonth) return <BeforeDemo firstMonth={firstMonth} />
  return <Month month={month} />
}

function Month({ month }: { month: string }) {
  const { format } = useTexts()
  const account = useSignedInAccount()
  const view = useMonth(month)
  const { recalculation, startProblem, recalculate } = useRecalculation(month)
  const csv = useMutation({
    mutationFn: getMonthCsv,
    onSuccess: (file, requestedMonth) => saveFile(file, `bodystack-meals-${requestedMonth}.csv`),
  })
  usePageTitle(format.month(month))

  return (
    <MonthPage
      month={month}
      view={toLoadable(view)}
      firstMonth={firstMonthOf(account)}
      lastMonth={account.today.slice(0, 7)}
      isDemo={account.isDemo}
      recalculation={recalculation}
      startProblem={startProblem}
      onRecalculate={() => {
        csv.reset()
        recalculate()
      }}
      onDownloadCsv={() => csv.mutate(month)}
      csvProblem={csv.error && csv.variables === month ? problemOf(csv.error) : null}
    />
  )
}
