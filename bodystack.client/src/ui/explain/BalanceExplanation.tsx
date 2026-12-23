import type { Eaten } from '../../api/contract'
import { useTexts } from '../texts'
import styles from './explain.module.css'
import { StepByStep } from './StepByStep'
import { Words } from './Words'

/** Eaten minus burned. */
export function BalanceExplanation({ eaten: { kcal: eaten, source }, burned, balance }: { eaten: Eaten; burned: number; balance: number }) {
  const { t, format } = useTexts()
  const larger = Math.max(eaten, burned)
  const result = balance < 0 ? 'deficitTitle' : balance > 0 ? 'surplusTitle' : 'evenTitle'

  return (
    <StepByStep
      picture={step => (
        <div className={styles.balance} aria-hidden="true">
          <i className={styles.eaten} style={{ width: `${(eaten / larger) * 100}%` }} />
          <i className={styles.resting} style={{ width: `${(burned / larger) * 100}%` }} hidden={step === 0} />
        </div>
      )}
      steps={[
        {
          name: t('explain.numbers.eaten'),
          title: <Words text="explain.balance.eatenTitle" amount={format.kcal(eaten)} />,
          help: [t(source === 'intervals' ? 'standIn.eaten' : 'explain.balance.eatenHelp')],
        },
        {
          name: t('explain.numbers.burned'),
          title: <Words text="explain.balance.burnedTitle" amount={format.kcal(burned)} />,
          help: [t('explain.balance.burnedHelp')],
        },
        {
          name: t('explain.result'),
          title: <Words text={`explain.balance.${result}`} amount={format.kcal(Math.abs(balance))} />,
          help: [
            `${format.number(eaten)} − ${format.number(burned)} = ${format.signed(balance)}`,
            t('explain.balance.resultHelp'),
          ],
        },
      ]}
    />
  )
}
