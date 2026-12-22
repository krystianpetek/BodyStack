import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Navigate } from 'react-router-dom'
import { connectFitatu, connectIntervals, connectSuunto, disconnect } from '../api/bodyStackApi'
import { problemOf } from '../api/client'
import type { Service } from '../api/contract'
import { ConnectionsPage } from '../ui/account/ConnectionsPage'
import { useTexts } from '../ui/texts'
import { paths } from './paths'
import { toLoadable, useConnections } from './queries'
import { useHistoryImport } from './useHistoryImport'
import { usePageTitle } from './usePageTitle'
import { useSignedInAccount } from './useSignedInAccount'

interface Change {
  service: Service
  apply: () => Promise<void>
}

export function ConnectionsScreen() {
  const { t } = useTexts()
  const { isDemo } = useSignedInAccount()
  const client = useQueryClient()
  const connections = useConnections(!isDemo)
  const history = useHistoryImport(!isDemo)
  usePageTitle(t('connections.title'))

  // A changed connection changes every day and month too, so everything but the account is fetched again.
  const change = useMutation({
    mutationFn: ({ apply }: Change) => apply(),
    onSuccess: () => client.invalidateQueries({ predicate: query => query.queryKey[0] !== 'account' }),
  })

  if (isDemo) return <Navigate to={paths.days} replace />

  return (
    <ConnectionsPage
      connections={toLoadable(connections)}
      history={history}
      request={
        change.variables
          ? {
              service: change.variables.service,
              isSending: change.isPending,
              problem: change.error ? problemOf(change.error) : null,
            }
          : null
      }
      onConnectFitatu={credentials =>
        change.mutate({ service: 'fitatu', apply: () => connectFitatu(credentials) })
      }
      onConnectSuunto={credentials =>
        change.mutate({ service: 'suunto', apply: () => connectSuunto(credentials) })
      }
      onConnectIntervals={credentials =>
        change.mutate({ service: 'intervals', apply: () => connectIntervals(credentials) })
      }
      onDisconnect={service => change.mutate({ service, apply: () => disconnect(service) })}
    />
  )
}
