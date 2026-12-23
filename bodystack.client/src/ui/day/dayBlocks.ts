import type { Burned, Eaten, Meal, Workout } from '../../api/contract'

export type BlockSource =
  | { kind: 'meal'; meal: Meal }
  /** Eaten calories of the whole day, without meals. */
  | { kind: 'eatenTotal' }
  | { kind: 'workout'; workout: Workout }
  | { kind: 'movement' }
  | { kind: 'resting' }

/** One part of a stack. */
export interface Block {
  id: string
  kcal: number
  source: BlockSource
}

/** Blocks from top to bottom, so the first meal of the day lies at the bottom. */
export function eatenBlocks(eaten: Eaten): Block[] {
  if (eaten.source === 'intervals') return [{ id: 'eaten-total', kcal: eaten.kcal, source: { kind: 'eatenTotal' } }]

  return eaten.meals
    .map((meal): Block => ({ id: `meal-${meal.key}`, kcal: meal.kcal, source: { kind: 'meal', meal } }))
    .reverse()
}

/** Blocks from top to bottom, with resting energy as the base. */
export function burnedBlocks(burned: Burned): Block[] {
  const workouts = burned.workouts
    .map((workout): Block => ({
      id: `workout-${workout.id}`,
      kcal: workout.kcal,
      source: { kind: 'workout', workout },
    }))
    .reverse()

  return [
    ...workouts,
    { id: 'movement', kcal: burned.dailyMovement, source: { kind: 'movement' } },
    { id: 'resting', kcal: burned.resting, source: { kind: 'resting' } },
  ]
}

export function dayBlocks(eaten: Eaten | null, burned: Burned | null): Block[] {
  return [...(eaten ? eatenBlocks(eaten) : []), ...(burned ? burnedBlocks(burned) : [])]
}
