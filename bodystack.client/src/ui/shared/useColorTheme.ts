import { useEffect, useState, useSyncExternalStore } from 'react'
import { readStored, store } from './storage'

export type ColorTheme = 'light' | 'dark'

const storageKey = 'bodystack.theme'
const themes = ['light', 'dark'] as const
const systemDark = '(prefers-color-scheme: dark)'

function subscribeToSystem(onChange: () => void) {
  const query = window.matchMedia(systemDark)
  query.addEventListener('change', onChange)
  return () => query.removeEventListener('change', onChange)
}

/** Follows the system theme until the person chooses one. */
export function useColorTheme() {
  const [chosen, setChosen] = useState<ColorTheme | null>(() => readStored(storageKey, themes))
  const systemIsDark = useSyncExternalStore(
    subscribeToSystem,
    () => window.matchMedia(systemDark).matches,
  )

  useEffect(() => {
    if (chosen) document.documentElement.dataset.theme = chosen
  }, [chosen])

  const theme: ColorTheme = chosen ?? (systemIsDark ? 'dark' : 'light')

  const toggleTheme = () => {
    const next = theme === 'dark' ? 'light' : 'dark'
    setChosen(next)
    store(storageKey, next)
  }

  return { theme, toggleTheme }
}
