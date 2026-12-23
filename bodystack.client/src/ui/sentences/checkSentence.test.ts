import { describe, expect, it } from 'vitest'
import { checkCauses, checkEffects, type WatchCheck } from '../../api/contract'
import { nightChecks, watchChecks } from '../preview/checkFixtures'
import { nightSentence, watchSentence, type CheckSentence } from './checkSentence'

/** With ordinary spaces, so the texts below can be read. */
function read({ template, result, help }: CheckSentence): string {
  return `${template.replace('{result}', result ?? '?')} ${help}`.replaceAll('\u00a0', ' ')
}

describe('nightSentence', () => {
  const lower = { ...nightChecks.lowerHrv, difference: -5.53, margin: 3.54 }

  it('says how much and between what', () => {
    expect(read(nightSentence(lower, 'pl'))).toBe(
      'Tak. Po dniu z deficytem ponad 500 kcal HRV w nocy było średnio niższe o 5,5 ms. Prawdopodobny zakres różnicy: od 2,0 ms do 9,1 ms.',
    )
    expect(read(nightSentence(lower, 'en'))).toBe(
      'Yes. After a day with a deficit over 500 kcal, HRV at night was 5.5 ms lower on average. The difference is likely between 2.0 ms and 9.1 ms.',
    )
  })

  it('writes sleep in hours and minutes', () => {
    const longer = { ...nightChecks.longerSleep, difference: 64.19, margin: 11.35 }

    expect(read(nightSentence(longer, 'pl'))).toBe(
      'Tak. Po dniu z ciężkim treningiem sen był średnio dłuższy o 1 h 4 min. Prawdopodobny zakres różnicy: od 53 min do 1 h 16 min.',
    )
  })

  it('says that a small difference may be hiding when none is visible', () => {
    const none = { ...nightChecks.noDifference, difference: -0.32, margin: 1.01 }

    expect(read(nightSentence(none, 'pl'))).toBe(
      'Nie widać różnicy. Po treningu zakończonym po 19:00 najniższe tętno w nocy było podobne jak zwykle. Zmierzona różnica to −0,3 ud./min, a prawdopodobny zakres sięga od −1,3 ud./min do 0,7 ud./min. Zero też się w nim mieści. Mała różnica może się więc ukrywać.',
    )
  })

  it('counts the nights when there are too few', () => {
    expect(read(nightSentence(nightChecks.tooFew, 'pl'))).toBe(
      'Za mało nocy, żeby odpowiedzieć. Po dniu z drzemką: nocy 8. Pozostałych nocy: 333. W każdej grupie potrzeba co najmniej 20.',
    )
  })

  it('never says that one thing causes the other', () => {
    for (const cause of checkCauses) {
      for (const effect of checkEffects) {
        const check = { ...lower, cause, effect }
        expect(read(nightSentence(check, 'pl'))).not.toMatch(/powoduje|przez|dzięki|wpływ/)
        expect(read(nightSentence(check, 'en'))).not.toMatch(/caus|because|due to|affect/)
      }
    }
  })
})

describe('watchSentence', () => {
  const tooMuch: WatchCheck = {
    ...watchChecks.tooMuch,
    watchKcal: 2664,
    bodyKcal: 2508,
    bodyMargin: 81,
    excess: 0.0622,
    excessMargin: 0.034,
  }

  it('says how much more the watch shows, and how sure that is', () => {
    expect(read(watchSentence(tooMuch, 'pl'))).toBe(
      'Zegarek pokazuje o około 6% więcej, niż wynika z jedzenia i wagi. Zegarek podaje 2664 kcal dziennie, a z jedzenia i wagi wychodzi 2508 kcal, z dokładnością do 81 kcal. Prawdopodobny zakres różnicy: od 2,8% do 9,6%.',
    )
  })

  it('says when it shows less', () => {
    expect(read(watchSentence({ ...tooMuch, excess: -0.0586 }, 'en'))).toMatch(
      /^The watch shows about 6% less than food and weight imply\..*between 2\.5% and 9\.3%\.$/,
    )
  })

  it('gives no result when the period is too short', () => {
    const sentence = watchSentence({ ...watchChecks.tooUncertain, excessMargin: 0.1203 }, 'pl')

    expect(sentence.result).toBeUndefined()
    expect(read(sentence)).toBe(
      'Ten okres jest za krótki, żeby ocenić zegarek. Wynik mógłby się mylić o 12% w każdą stronę, a przydatny jest dopiero przy 5% lub mniej. Wybierz dłuższy okres.',
    )
  })

  it('does not offer a short period with a narrow range as nearly good enough', () => {
    const { result, ...sentence } = watchSentence(watchChecks.tooShort, 'pl')

    expect(result).toBeUndefined()
    expect(read(sentence)).toBe(
      'Ten okres jest za krótki, żeby ocenić zegarek. Potrzeba co najmniej 12 tygodni. W krótszym okresie wynik często tylko przypadkiem wygląda na dokładny.',
    )
    expect(watchSentence(watchChecks.tooShort, 'en').help).toContain('at least 12 weeks')
  })

  it('does not suggest a longer period than there is', () => {
    const longest = { ...watchChecks.tooUncertain, weeks: 16 }

    expect(read(watchSentence(longest, 'pl'))).not.toMatch(/dłuższy okres|za krótki/)
  })

  it.each([
    ['noWeights', 'Do oceny zegarka potrzebna jest Twoja waga.'],
    ['tooFewWeights', 'Ważenia w tym okresie: 9. Potrzeba co najmniej 24'],
    ['weightsTooClose', 'Ważenia są zbyt blisko siebie'],
    ['tooFewDays', 'Pełne dni w tym okresie: 31. Potrzeba co najmniej 42.'],
  ] as const)('explains what is missing: %s', (name, text) => {
    expect(read(watchSentence(watchChecks[name], 'pl'))).toContain(text)
  })
})
