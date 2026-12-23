import type { Burned, Workout } from '../../api/contract'
import { crossesMidnight } from '../day/crossesMidnight'
import { useDayNames } from '../day/useDayNames'
import { Facts } from '../shared/Facts'
import { useTexts } from '../texts'
import { BurnedChart, type ChartStep } from './BurnedChart'
import { StepByStep, type Step } from './StepByStep'
import { sum } from './sum'
import { Words } from './Words'

/** Samples, workouts, the overlap of the two, and the result with resting energy. */
export function BurnedExplanation({ burned, date }: { burned: Burned; date: string }) {
  const { t, format } = useTexts()
  const { workoutName } = useDayNames()
  const counted = burned.workouts.filter(workout => workout.kcal > 0)
  const { number, kcal, duration } = format

  // Without a workout there is nothing that could count twice.
  const pictures: ChartStep[] = counted.length > 0 ? ['samples', 'workouts', 'overlap', 'result'] : ['samples', 'result']

  const samples: Step = {
    name: t('explain.burned.samples'),
    title: <Words text="explain.burned.samplesTitle" amount={kcal(burned.inSamples)} />,
    help: [
      t('explain.burned.samplesHelp'),
      counted.length > 0 && t('explain.burned.samplesInWorkouts'),
      burned.workouts.some(workout => !workout.wholeKcal) && t('explain.burned.withoutKcal'),
    ],
  }

  const workouts: Step = {
    name: t('explain.burned.workouts'),
    title: <Words text={titleOf(counted, burned, date)} amount={kcal(burned.inWorkouts)} />,
    help: [
      t('explain.burned.workoutsHelp', { amount: kcal(burned.countedTwice) }),
      ...counted.map(workout => partText(workout)),
    ],
    list:
      counted.length > 1 ? (
        <Facts facts={counted.map(workout => [workoutName(workout), kcal(workout.kcal)])} />
      ) : undefined,
  }

  const overlap: Step = {
    name: t('explain.burned.overlap'),
    title:
      burned.overlap > 0 ? (
        <Words text="explain.burned.overlapTitle" amount={kcal(burned.overlap)} />
      ) : (
        t('explain.burned.noOverlapTitle')
      ),
    help: [
      t('explain.burned.overlapHelp', {
        movement: kcal(burned.dailyMovement),
        workouts: kcal(burned.inWorkouts),
      }),
    ],
  }

  const result: Step = {
    name: t('explain.result'),
    title: (
      <>
        <Words text="explain.burned.restingTitle" amount={kcal(burned.resting)} />{' '}
        <Words text="explain.burned.resultTitle" amount={kcal(burned.kcal)} />
      </>
    ),
    help: [
      sum(
        [burned.dailyMovement, ...(counted.length > 0 ? [burned.inWorkouts] : []), burned.resting].map(value => number(value)),
        number(burned.kcal),
      ),
      t(counted.length > 0 ? 'explain.burned.restingOutside' : 'explain.burned.restingHelp', {
        amount: kcal(burned.restingPerDay),
        time: duration(burned.restingSeconds),
      }),
    ],
  }

  /** Why less than the number on the watch counts. */
  function partText(workout: Workout): string | null {
    if (workout.wholeKcal === null || workout.wholeKcal - workout.kcal <= 1) return null
    const amounts = { whole: kcal(workout.wholeKcal), part: kcal(workout.kcal) }
    return t(crossesMidnight(workout, date) ? 'explain.burned.pastMidnight' : 'explain.burned.shared', amounts)
  }

  return (
    <StepByStep
      number="burned"
      picture={step => <BurnedChart burned={burned} step={pictures[step]} />}
      steps={counted.length > 0 ? [samples, workouts, overlap, result] : [samples, result]}
    />
  )
}

function titleOf(counted: Workout[], burned: Burned, date: string) {
  if (counted.length !== 1) return 'explain.burned.workoutsTitle'
  const [workout] = counted
  return crossesMidnight(workout, date) && (workout.wholeKcal ?? 0) > burned.inWorkouts
    ? 'explain.burned.workoutPartTitle'
    : 'explain.burned.workoutTitle'
}
