import { render } from '@testing-library/react'
import { createInstance } from 'i18next'
import type { ReactElement } from 'react'
import { I18nextProvider, initReactI18next } from 'react-i18next'
import { MemoryRouter } from 'react-router-dom'
import { registerTexts } from '../texts'
import type { Language } from '../texts/format'

/** Renders with texts and a router, the way the app will. */
export function renderUi(ui: ReactElement, language: Language = 'pl') {
  const i18n = createInstance()
  void i18n.use(initReactI18next).init({
    lng: language,
    resources: {},
    initAsync: false,
    interpolation: { escapeValue: false },
  })
  registerTexts(i18n)

  return render(
    <I18nextProvider i18n={i18n}>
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
