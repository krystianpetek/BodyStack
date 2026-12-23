import { useEffect, useRef } from 'react'
import type { NumberName } from './numbers'

/** Puts the focus back on the number whose explanation was just closed. */
export function useReturnToNumber(number: NumberName | null) {
  const previous = useRef(number)

  useEffect(() => {
    if (previous.current && !number) {
      document.querySelector<HTMLElement>(`[data-number=${previous.current}]`)?.focus()
    }
    previous.current = number
  }, [number])
}
