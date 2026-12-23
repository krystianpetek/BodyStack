import type { RacePlanView, Runner } from '../../api/races'
import { Facts, type Fact } from '../shared/Facts'
import shared from '../shared/shared.module.css'
import { sourceUrl } from '../explain/rules'
import { useTexts } from '../texts'
import styles from './RacePage.module.css'

/** Says how much of the answer comes from the person's own runs, and that it is an estimate. */
export function RaceBasis({ view: { runner, estimate } }: { view: RacePlanView }) {
  const { t, format } = useTexts()

  return (
    <section className={styles.basis}>
      <h2>{t('race.basis.title')}</h2>
      {runner ? (
        <p>{t(`race.basis.${runner.energyFit}`, { runs: format.number(runner.energyRuns) })}</p>
      ) : null}
      {runner ? <RunnerFacts runner={runner} intensity={estimate?.intensity ?? null} /> : null}
      <p>{t('race.basis.disclaimer')}</p>
      <a className={shared.secondary} href={sourceUrl('docs/RACE-MODEL.md')}>
        {t('race.basis.source')}
      </a>
    </section>
  )
}

function RunnerFacts({ runner, intensity }: { runner: Runner; intensity: number | null }) {
  const { t, format } = useTexts()
  const facts: Fact[] = [
    [
      runner.kilogramsOn
        ? t('race.basis.kilogramsOn', { date: format.fullDate(runner.kilogramsOn) })
        : t('race.basis.kilograms'),
      format.kilograms(runner.kilograms),
    ],
  ]
  if (runner.kcalPerKilometer !== null && runner.kcalPer100MetersOfAscent !== null) {
    facts.push(
      [t('race.basis.perKilometer'), format.kcal(runner.kcalPerKilometer)],
      [t('race.basis.perAscent'), format.kcal(runner.kcalPer100MetersOfAscent)],
    )
  }
  if (runner.secondsPerKilometer !== null) {
    facts.push([
      t('race.basis.pace'),
      t('race.basis.paceValue', { pace: format.pace(runner.secondsPerKilometer) }),
    ])
  }
  if (runner.secondsPer100MetersOfAscent !== null) {
    facts.push([t('race.basis.paceAscent'), format.wait(runner.secondsPer100MetersOfAscent)])
  }
  facts.push([
    t(runner.fitnessRuns > 0 ? 'race.basis.capacity' : 'race.basis.capacityTypical'),
    `${format.number(runner.maxOxygen)}\u00a0ml/kg/min`,
  ])
  if (intensity !== null) facts.push([t('race.basis.intensity'), format.percent(intensity / 100)])
  if (runner.usualCarbohydrate !== null) {
    facts.push([t('race.basis.usual'), format.grams(runner.usualCarbohydrate)])
  }

  return (
    <div className={styles.facts}>
      <Facts facts={facts} />
    </div>
  )
}
