import { useState } from 'react'
import { readStored, store } from './storage'

/** A day or month as a picture (stacks, chart) or as a sentence. */
export type View = 'picture' | 'sentence'

const views = ['picture', 'sentence'] as const

/** Remembers the chosen view in the browser. The landing page and the app remember their own. */
export function useStoredView(place: 'landing' | 'app', initial: View) {
  const key = `bodystack.view.${place}`
  const [view, setView] = useState<View>(() => readStored(key, views) ?? initial)

  const changeView = (next: View) => {
    setView(next)
    store(key, next)
  }

  return [view, changeView] as const
}
