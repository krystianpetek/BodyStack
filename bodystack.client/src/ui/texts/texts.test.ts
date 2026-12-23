import { describe, expect, it } from 'vitest'
import { en } from './en'
import { pl } from './pl'

/** Every text with its place, such as "landing.title". */
function textsOf(value: object, path = ''): [place: string, text: string][] {
  return Object.entries(value).flatMap(([key, child]) =>
    typeof child === 'string' ? [[path + key, child] as [string, string]] : textsOf(child, `${path}${key}.`),
  )
}

/** What the app is made of. People who use it need none of these words. */
const technical = new RegExp(
  [
    String.raw`\.NET\b|ASP\.NET|\bC#|SignalR|WebSocket|Postgre|\bSQL|Entity Framework|\bEF Core`,
    String.raw`\bReact|TypeScript|JavaScript|\bVite|TanStack|i18next|Docker|Cloudflare|GitHub`,
    String.raw`\b(https?|json|url|uuid|jwt|csrf|cookies?|backend|frontend)\b`,
    String.raw`\b(cache|server|database|endpoint|websocket|token|commit|sync|request|session|import job|source code|in the code)`,
    String.raw`serwer|baz[aąęy] danych|bazie danych|zapyta(nia|ń)|tokenu?\b|synchroniz|pamięci podręcznej|sesj[aąęi]|w kodzie|w logach`,
  ].join('|'),
  'i',
)

describe.each([
  ['Polish', pl],
  ['English', en],
])('the %s texts', (_, texts) => {
  const all = textsOf(texts)

  // An empty text would show its place, such as "month.value.future", instead of nothing.
  it('are never empty', () => {
    expect(all.filter(([, text]) => text.trim() === '')).toEqual([])
  })

  it('name no technology', () => {
    expect(all.filter(([, text]) => technical.test(text))).toEqual([])
  })

  it('say "API" only where the settings of intervals.icu do', () => {
    expect(all.filter(([, text]) => /\bAPI\b/.test(text)).map(([place]) => place)).toEqual(['connections.apiKeyHint'])
  })

  it('say "demo" only on the way in and on the way out', () => {
    expect(all.filter(([, text]) => /demo/i.test(text)).map(([place]) => place)).toEqual([
      'common.leaveDemo',
      'landing.openDemo',
      'landing.openingDemo',
    ])
  })
})

it.each(['Built with .NET, PostgreSQL, SignalR and React.', 'Zobacz regułę w kodzie', 'Wklej nowy token.'])(
  'would notice "%s"',
  text => expect(text).toMatch(technical),
)
