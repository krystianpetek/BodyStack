import type { ReactElement } from 'react'
import type { NightCheck, WatchCheck } from '../../api/contract'
import { QuestionPage } from '../check/QuestionPage'
import { WatchPage } from '../check/WatchPage'
import { WeightsSection, type WeightsSectionProps } from '../check/WeightsSection'
import { nightChecks, watchChecks, weightPreview, weights } from './checkFixtures'
import { demo, failed, ignore, inApp, person, ready } from './inApp'

function question(check: NightCheck, isUpdating = false) {
  return inApp(<QuestionPage question={check} check={ready(check)} isUpdating={isUpdating} onAsk={ignore} />)
}

const weightProps: WeightsSectionProps = {
  weights: ready(weights),
  today: '2026-12-22',
  isDemo: false,
  intervals: watchChecks.tooMuch.intervals,
  request: null,
  chosenFile: null,
  onChange: ignore,
  onChooseFile: ignore,
}

function watch(check: WatchCheck, changes: Partial<WeightsSectionProps> = {}) {
  const props = { ...weightProps, ...changes }
  return inApp(
    <WatchPage weeks={check.weeks} check={ready(check)}>
      <WeightsSection {...props} />
    </WatchPage>,
    props.isDemo ? demo : person,
  )
}

const file = new File([], 'waga-z-aplikacji.csv')
const byHand: Partial<WeightsSectionProps> = { intervals: { status: 'disconnected', fetchedAt: null } }

export const checkStates: Record<string, ReactElement> = {
  'check-yes': question(nightChecks.lowerHrv),
  'check-yes-sleep-hard-workout': question(nightChecks.longerSleep),
  'check-no-difference': question(nightChecks.noDifference),
  'check-too-few': question(nightChecks.tooFew),
  'check-no-nights': question(nightChecks.nothing),
  'check-updating': question(nightChecks.lowerHrv, true),
  'check-loading': inApp(
    <QuestionPage question={{ cause: 'deficit', effect: 'hrv' }} check={{ status: 'loading' }} onAsk={ignore} />,
  ),
  'check-not-connected': inApp(
    <QuestionPage question={{ cause: 'deficit', effect: 'hrv' }} check={failed('connection_missing')} onAsk={ignore} />,
    person,
  ),

  'watch-too-much': watch(watchChecks.tooMuch),
  'watch-demo': watch(watchChecks.tooMuch, { isDemo: true }),
  'watch-too-little': watch(watchChecks.tooLittle),
  'watch-agrees': watch(watchChecks.agrees),
  'watch-too-uncertain': watch(watchChecks.tooUncertain),
  'watch-too-short': watch(watchChecks.tooShort),
  'watch-too-few-days': watch(watchChecks.tooFewDays),
  'watch-too-few-weights': watch(watchChecks.tooFewWeights, { ...byHand, weights: ready(weights.slice(-9)) }),
  'watch-weights-too-close': watch(watchChecks.weightsTooClose),
  'watch-no-weights': watch(watchChecks.noWeights, { ...byHand, weights: ready([]) }),
  'watch-loading': inApp(
    <WatchPage weeks={12} check={{ status: 'loading' }}>
      <WeightsSection {...weightProps} weights={{ status: 'loading' }} />
    </WatchPage>,
    person,
  ),
  'watch-not-connected': inApp(
    <WatchPage weeks={12} check={failed('connection_missing')}>
      <WeightsSection {...weightProps} {...byHand} />
    </WatchPage>,
    person,
  ),

  'watch-weight-saved': watch(watchChecks.tooMuch, {
    request: { change: { kind: 'save', weight: { date: '2026-12-22', kg: 73.4 } }, isSending: false, problem: null },
  }),
  'watch-weight-deleted': watch(watchChecks.tooMuch, {
    request: { change: { kind: 'delete', weight: { date: '2026-12-22', kg: 73.4 } }, isSending: false, problem: null },
  }),
  'watch-file-preview': watch(watchChecks.tooMuch, { chosenFile: { file, preview: weightPreview, problem: null } }),
  'watch-file-unreadable': watch(watchChecks.tooMuch, {
    chosenFile: { file, preview: null, problem: { code: 'weights_unreadable' } },
  }),
  'watch-file-other-unit': watch(watchChecks.tooMuch, {
    chosenFile: { file, preview: null, problem: { code: 'weights_other_unit' } },
  }),
  'watch-intervals-busy': watch(watchChecks.tooMuch, {
    request: {
      change: { kind: 'refresh' },
      isSending: false,
      problem: { code: 'service_busy', retryAfterSeconds: 840 },
    },
  }),
  'watch-intervals-expired': watch(watchChecks.tooMuch, { intervals: { status: 'expired', fetchedAt: null } }),
}
