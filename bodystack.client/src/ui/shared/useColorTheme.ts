import { useState, useSyncExternalStore } from 'react'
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

/** Run before the first render, so the page does not flash in the other theme. */
export function applyChosenTheme(chosen = readStored(storageKey, themes)) {
  if (chosen) document.documentElement.dataset.theme = chosen
}

/** Follows the system theme until the person chooses one. */
export function useColorTheme() {
  const [chosen, setChosen] = useState<ColorTheme | null>(() => readStored(storageKey, themes))
  const systemIsDark = useSyncExternalStore(
    subscribeToSystem,
    () => window.matchMedia(systemDark).matches,
  )

  const theme: ColorTheme = chosen ?? (systemIsDark ? 'dark' : 'light')

  const toggleTheme = () => {
    const next = theme === 'dark' ? 'light' : 'dark'
    setChosen(next)
    store(storageKey, next)
    applyChosenTheme(next)
  }

  return { theme, toggleTheme }
}
