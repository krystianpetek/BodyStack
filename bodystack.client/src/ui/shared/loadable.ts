import type { Problem } from '../../api/contract'

/** Data a screen is waiting for, has received, or could not get. */
export type Loadable<T> =
  | { status: 'loading' }
  | { status: 'failed'; problem: Problem; onRetry: () => void }
  | { status: 'ready'; data: T }
