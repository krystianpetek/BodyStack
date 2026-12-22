/** Browser storage can be switched off, and the app has to work without it. */
export function readStored<T extends string>(key: string, allowed: readonly T[]): T | null {
  try {
    const value = localStorage.getItem(key)
    return allowed.find(option => option === value) ?? null
  } catch {
    return null
  }
}

export function forget(key: string) {
  try {
    localStorage.removeItem(key)
  } catch {
    // Then nothing could have been stored either.
  }
}

export function store(key: string, value: string) {
  try {
    localStorage.setItem(key, value)
  } catch {
    // The choice then lasts until the page is closed.
  }
}
