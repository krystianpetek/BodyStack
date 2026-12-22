import type { Language } from '../texts/format'
import { english } from './english'
import { polish } from './polish'
import type { Wording } from './wording'

export const wordings: Record<Language, Wording> = { pl: polish, en: english }

export type PhraseKey = 'eaten' | 'burned' | 'sleep'

/** A template such as "W poniedziałek było {eaten}." and the coloured phrases that go into it. */
export interface Sentence {
  template: string
  phrases: Partial<Record<PhraseKey, string>>
}

export type SentencePart =
  | { kind: 'text'; text: string }
  /** `after` is the punctuation that must stay on the same line as the phrase. */
  | { kind: 'phrase'; key: PhraseKey; text: string; after: string }

export function placeholder(key: PhraseKey): string {
  return `{${key}}`
}

export function splitSentence({ template, phrases }: Sentence): SentencePart[] {
  return template
    .split(/(\{\w+\}[.,]?)/)
    .filter(piece => piece !== '')
    .map(piece => {
      const match = /^\{(\w+)\}([.,]?)$/.exec(piece)
      if (!match) return { kind: 'text', text: piece }
      const key = match[1] as PhraseKey
      return { kind: 'phrase', key, text: phrases[key] ?? '', after: match[2] }
    })
}

export function plainText(sentence: Sentence): string {
  return splitSentence(sentence)
    .map(part => (part.kind === 'text' ? part.text : part.text + part.after))
    .join('')
}
