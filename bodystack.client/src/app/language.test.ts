import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setUpLanguage } from './language'

describe('setUpLanguage', () => {
  beforeEach(() => localStorage.clear())
  afterEach(() => vi.restoreAllMocks())

  it.each([
    ['pl', 'pl'],
    ['pl-PL', 'pl'],
    ['en-US', 'en'],
    ['de', 'en'],
  ])('starts a browser set to %s in %s', (browser, expected) => {
    vi.spyOn(navigator, 'language', 'get').mockReturnValue(browser)

    expect(setUpLanguage().language).toBe(expected)
    expect(document.documentElement.lang).toBe(expected)
  })

  it('remembers the language the person chose', async () => {
    vi.spyOn(navigator, 'language', 'get').mockReturnValue('pl')

    await setUpLanguage().changeLanguage('en')

    expect(document.documentElement.lang).toBe('en')
    expect(setUpLanguage().language).toBe('en')
  })
})
