import { render } from '@testing-library/react'
import type { ReactElement } from 'react'
import { I18nextProvider } from 'react-i18next'
import { MemoryRouter } from 'react-router-dom'
import { createTexts } from '../texts'
import type { Language } from '../texts/format'

/** Renders with texts and a router, the way the app will. */
export function renderUi(ui: ReactElement, language: Language = 'pl') {
  return render(
    <I18nextProvider i18n={createTexts(language)}>
      <MemoryRouter>{ui}</MemoryRouter>
    </I18nextProvider>,
  )
}

/** jsdom has no media queries. Returns a function that changes the system theme. */
export function stubSystemTheme(isDark: boolean) {
  const query = Object.assign(new EventTarget(), { matches: isDark })
  window.matchMedia = () => query as MediaQueryList

  return (nextIsDark: boolean) => {
    query.matches = nextIsDark
    query.dispatchEvent(new Event('change'))
  }
}
