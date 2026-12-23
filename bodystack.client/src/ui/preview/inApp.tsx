import type { ReactElement } from 'react'
import type { Account } from '../../api/contract'
import { AppShell } from '../shared/AppShell'
import type { Loadable } from '../shared/loadable'

export const ignore = () => {}
export const demo: Account = { email: 'demo@example.com', isDemo: true, today: '2026-12-22' }
export const person: Account = { email: 'ola@example.com', isDemo: false, today: '2026-12-22' }

export function ready<T>(data: T): Loadable<T> {
  return { status: 'ready', data }
}

export function failed(code: string): Loadable<never> {
  return { status: 'failed', problem: { code }, onRetry: ignore }
}

export function inApp(content: ReactElement, account: Account | null = demo) {
  return (
    <AppShell account={account} onSignOut={ignore}>
      {content}
    </AppShell>
  )
}
