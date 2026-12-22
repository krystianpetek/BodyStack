import i18n from 'i18next'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { initReactI18next } from 'react-i18next'
import { registerTexts } from '../texts'
import { Preview } from './Preview'

// Development only: open /preview.html while `npm run dev` is running.
// Vite builds index.html alone, so nothing from this folder reaches the production build.

const parameters = new URLSearchParams(window.location.search)

void i18n.use(initReactI18next).init({
  lng: parameters.get('lang') ?? 'pl',
  resources: {},
  interpolation: { escapeValue: false },
})
registerTexts(i18n)
document.documentElement.lang = i18n.language
i18n.on('languageChanged', language => {
  document.documentElement.lang = language
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <Preview />
  </StrictMode>,
)
