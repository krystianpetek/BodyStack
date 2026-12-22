import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { I18nextProvider } from 'react-i18next'
import { createTexts } from '../texts'
import '../theme.css'
import { Preview } from './Preview'

// Development only: open /preview.html while `npm run dev` is running.
// Vite builds index.html alone, so nothing from this folder reaches the production build.

const language = new URLSearchParams(window.location.search).get('lang') === 'en' ? 'en' : 'pl'
const i18n = createTexts(language)
document.documentElement.lang = language
i18n.on('languageChanged', next => {
  document.documentElement.lang = next
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <I18nextProvider i18n={i18n}>
      <Preview />
    </I18nextProvider>
  </StrictMode>,
)
