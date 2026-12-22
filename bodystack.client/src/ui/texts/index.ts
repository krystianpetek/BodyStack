import { createInstance } from 'i18next'
import { initReactI18next, useTranslation } from 'react-i18next'
import { en } from './en'
import { createFormat, type Language } from './format'
import { pl } from './pl'

export function createTexts(language: Language) {
  const i18n = createInstance()
  void i18n.use(initReactI18next).init({
    lng: language,
    resources: { pl: { translation: pl }, en: { translation: en } },
    initAsync: false,
    interpolation: { escapeValue: false },
  })
  return i18n
}

export function useTexts() {
  const { t, i18n } = useTranslation()
  const language: Language = i18n.language === 'pl' ? 'pl' : 'en'

  return { t, language, format: createFormat(language), changeLanguage: i18n.changeLanguage }
}
