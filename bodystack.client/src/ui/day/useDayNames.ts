import type { Meal } from '../../api/contract'
import { useTexts } from '../texts'
import type { BlockSource } from './dayBlocks'

/** Names of meals, workouts and blocks in the current language. */
export function useDayNames() {
  const { t } = useTexts()

  const mealName = (meal: Meal) => t(`meals.${meal.key}`, { defaultValue: meal.name })
  const workoutName = (workout: { type: string }) =>
    t(`workouts.${workout.type}`, { defaultValue: t('workouts.other') })

  const blockName = (source: BlockSource) => {
    switch (source.kind) {
      case 'meal':
        return mealName(source.meal)
      case 'eatenTotal':
        return t('day.wholeDay')
      case 'workout':
        return workoutName(source.workout)
      case 'movement':
        return t('day.dailyMovement')
      case 'resting':
        return t('day.resting')
    }
  }

  return { mealName, workoutName, blockName }
}
