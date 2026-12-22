import { readStored, store } from '../ui/shared/storage'
import { createTexts } from '../ui/texts'

const storageKey = 'bodystack.language'

/** The language chosen earlier, otherwise Polish for a Polish browser and English for any other. */
function initialLanguage() {
  return readStored(storageKey, ['pl', 'en']) ?? (navigator.language.startsWith('pl') ? 'pl' : 'en')
}

export function setUpLanguage() {
  const i18n = createTexts(initialLanguage())
  document.documentElement.lang = i18n.language
  i18n.on('languageChanged', language => {
    document.documentElement.lang = language
    store(storageKey, language)
  })
  return i18n
}
