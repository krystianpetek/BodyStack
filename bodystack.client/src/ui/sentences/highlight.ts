/** The colour behind a phrase: food, energy used, or neither. */
export type Tone = 'eaten' | 'burned' | 'light'

/** Text with coloured phrases, which only draw attention and cannot be clicked. */
export type Highlighted = (string | { text: string; tone: Tone })[]

export function plainHighlighted(parts: Highlighted): string {
  return parts.map(part => (typeof part === 'string' ? part : part.text)).join('')
}
