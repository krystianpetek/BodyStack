import type { Eaten } from '../../api/contract'
import { nutrientFacts, nutrients } from '../day/nutrientFacts'
import { useDayNames } from '../day/useDayNames'
import { Facts } from '../shared/Facts'
import { useTexts } from '../texts'
import styles from './explain.module.css'
import { PartsBar, type Part } from './PartsBar'
import { StepByStep } from './StepByStep'
import { sum } from './sum'
import { Words } from './Words'

/** Products make up meals, and meals make up the day. */
export function EatenExplanation({ eaten }: { eaten: Eaten }) {
  return eaten.source === 'intervals' ? <TotalExplanation eaten={eaten} /> : <MealsExplanation eaten={eaten} />
}

function MealsExplanation({ eaten }: { eaten: Eaten }) {
  const { t, format } = useTexts()
  const { mealName } = useDayNames()

  const part = (name: string, kcal: number): Part => ({ name, value: format.kcal(kcal), size: kcal, color: 'eaten' })
  const products = eaten.meals.map(meal =>
    meal.items.length > 0
      ? meal.items.map(item => part(item.name, item.kcal))
      : [part(mealName(meal), meal.kcal)],
  )
  const meals = eaten.meals.map(meal => [part(mealName(meal), meal.kcal)])
  const amount = format.kcal(eaten.kcal)

  return (
    <StepByStep
      picture={step => <PartsBar parts={step === 0 ? products : meals} isWhole={step === 2} />}
      steps={[
        {
          name: t('explain.eaten.products'),
          title: <Words text="explain.eaten.productsTitle" amount={amount} />,
          help: [t('explain.eaten.productsHelp')],
          list: (
            <div className={styles.columns}>
              {eaten.meals.map(meal => (
                <section key={meal.key}>
                  <h3>{mealName(meal)}</h3>
                  {meal.items.length > 0 ? (
                    <Facts facts={meal.items.map(item => [item.name, format.kcal(item.kcal)])} />
                  ) : (
                    <p>{t('details.noItems')}</p>
                  )}
                </section>
              ))}
            </div>
          ),
        },
        {
          name: t('explain.eaten.meals'),
          title: t('explain.eaten.mealsTitle'),
          help: [t('explain.eaten.mealsHelp')],
          list: <Facts facts={eaten.meals.map(meal => [mealName(meal), format.kcal(meal.kcal)])} />,
        },
        {
          name: t('explain.result'),
          title: <Words text="explain.eaten.resultTitle" amount={amount} />,
          help: [sum(eaten.meals.map(meal => format.number(meal.kcal)), format.number(eaten.kcal))],
          list: (
            <>
              <h3>{t('explain.eaten.nutrients')}</h3>
              <Facts facts={nutrientFacts(eaten, nutrients, t, format)} />
            </>
          ),
        },
      ]}
    />
  )
}

/** One number for the whole day, because intervals.icu does not know the meals. */
function TotalExplanation({ eaten }: { eaten: Eaten }) {
  const { t, format } = useTexts()
  const amount = format.kcal(eaten.kcal)
  const facts = nutrientFacts(eaten, nutrients, t, format)

  return (
    <StepByStep
      picture={() => <PartsBar parts={[[{ name: t('day.wholeDay'), value: amount, size: eaten.kcal, color: 'eaten' }]]} />}
      steps={[
        {
          name: t('explain.result'),
          title: <Words text="explain.eaten.totalTitle" amount={amount} />,
          help: [t('standIn.eaten'), t('standIn.noMeals')],
          list:
            facts.length > 0 ? (
              <>
                <h3>{t('explain.eaten.nutrients')}</h3>
                <Facts facts={facts} />
              </>
            ) : null,
        },
      ]}
    />
  )
}
