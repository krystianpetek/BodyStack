import type { Eaten } from '../../api/contract'
import type { Fact } from '../shared/Facts'
import type { useTexts } from '../texts'

export const nutrients = ['protein', 'carbohydrate', 'fat', 'fiber', 'sugars', 'salt'] as const

/** Leaves out what the source of the eaten calories does not say. */
export function nutrientFacts(
  eaten: Eaten,
  names: readonly (typeof nutrients)[number][],
  t: ReturnType<typeof useTexts>['t'],
  format: ReturnType<typeof useTexts>['format'],
): Fact[] {
  return names.flatMap((name): Fact[] => {
    const amount = eaten[name]
    return amount === null ? [] : [[t(`details.${name}`), format.grams(amount)]]
  })
}
