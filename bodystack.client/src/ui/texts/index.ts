import type { i18n } from 'i18next'
import { useTranslation } from 'react-i18next'
import { en } from './en'
import { createFormat, type Language } from './format'
import { pl } from './pl'

const namespace = 'ui'

/** Adds the texts of this UI to an i18next instance that is already set up. */
export function registerTexts(instance: i18n) {
  instance.addResourceBundle('pl', namespace, pl)
  instance.addResourceBundle('en', namespace, en)
}

export function useTexts() {
  const { t, i18n } = useTranslation(namespace)
  const language: Language = i18n.language.startsWith('pl') ? 'pl' : 'en'

  return { t, language, format: createFormat(language), changeLanguage: i18n.changeLanguage }
}
