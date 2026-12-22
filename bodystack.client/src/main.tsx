import { QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { I18nextProvider } from 'react-i18next'
import { BrowserRouter } from 'react-router-dom'
import { App } from './app/App'
import { setUpLanguage } from './app/language'
import { createQueryClient } from './app/queries'
import { forget } from './ui/shared/storage'
import { applyChosenTheme } from './ui/shared/useColorTheme'
import './ui/theme.css'

applyChosenTheme()
// Older versions kept the Suunto token in the browser.
forget('suunto.sstAuthorization')

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <I18nextProvider i18n={setUpLanguage()}>
      <QueryClientProvider client={createQueryClient()}>
        <BrowserRouter>
          <App />
        </BrowserRouter>
      </QueryClientProvider>
    </I18nextProvider>
  </StrictMode>,
)
