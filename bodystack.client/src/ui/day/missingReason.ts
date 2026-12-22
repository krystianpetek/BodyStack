import type { Connection, ConnectionStatus, MissingSide, Service } from '../../api/contract'

/**
 * Why a side of the day is missing: the connection is broken,
 * or it works and there was simply nothing to fetch ('connected').
 */
export type MissingReason = ConnectionStatus

export const serviceOf: Record<MissingSide, Service> = { meals: 'fitatu', watch: 'suunto' }

export function missingReason(side: MissingSide, connections: Connection[] = []): MissingReason {
  return connections.find(({ service }) => service === serviceOf[side])?.status ?? 'connected'
}
