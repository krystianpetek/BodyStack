import type { Eaten } from '../../api/contract'
import { useDayNames } from '../day/useDayNames'
import { Facts, type Fact } from '../shared/Facts'
import { useTexts } from '../texts'
import styles from './explain.module.css'
import { PartsBar, type Part } from './PartsBar'
import { StepByStep } from './StepByStep'
import { sum } from './sum'
import { Words } from './Words'

const nutrients = ['protein', 'carbohydrate', 'fat', 'fiber', 'sugars', 'salt'] as const

/** Products make up meals, and meals make up the day. */
export function EatenExplanation({ eaten }: { eaten: Eaten }) {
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
      number="eaten"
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
              <Facts facts={nutrients.map((name): Fact => [t(`details.${name}`), format.grams(eaten[name])])} />
            </>
          ),
        },
      ]}
    />
  )
}
