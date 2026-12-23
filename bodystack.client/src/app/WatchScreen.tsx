import { Navigate, useParams } from 'react-router-dom'
import { watchPeriods } from '../api/contract'
import { WatchPage } from '../ui/check/WatchPage'
import { WeightsSection } from '../ui/check/WeightsSection'
import { useTexts } from '../ui/texts'
import { NotFound } from './NotFound'
import { paths } from './paths'
import { toLoadable, useConnections, useWatchCheck, useWeights } from './queries'
import { usePageTitle } from './usePageTitle'
import { useSignedInAccount } from './useSignedInAccount'
import { useWeightChanges } from './useWeightChanges'

const usualWeeks = 12

export function WatchScreen() {
  const { weeks } = useParams()

  if (weeks === undefined) return <Navigate to={paths.watchPeriod(usualWeeks)} replace />
  const period = watchPeriods.find(known => String(known) === weeks)
  return period ? <Watch weeks={period} /> : <NotFound />
}

function Watch({ weeks }: { weeks: number }) {
  const { t } = useTexts()
  const { today, isDemo } = useSignedInAccount()
  const check = useWatchCheck(weeks)
  const weights = useWeights()
  const connections = useConnections(!isDemo)
  const changes = useWeightChanges()
  usePageTitle(t('check.watchTitle'))

  return (
    <WatchPage weeks={weeks} check={toLoadable(check)} isUpdating={check.isPlaceholderData}>
      <WeightsSection
        weights={toLoadable(weights)}
        today={today}
        isDemo={isDemo}
        intervals={
          connections.data && {
            status: connections.data.find(({ service }) => service === 'intervals')?.status ?? 'disconnected',
            fetchedAt: check.data?.intervals.fetchedAt ?? null,
          }
        }
        {...changes}
      />
    </WatchPage>
  )
}
