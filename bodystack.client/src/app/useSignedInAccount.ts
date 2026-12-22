import { useOutletContext } from 'react-router-dom'
import type { Account } from '../api/contract'

/** For the screens inside SignedInLayout, which always have an account. */
export function useSignedInAccount() {
  return useOutletContext<Account>()
}
