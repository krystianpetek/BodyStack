import { useTexts } from '../ui/texts'
import { DeadEnd } from './DeadEnd'
import { paths } from './paths'

/** For addresses of days and months from before the demo begins. */
export function BeforeDemo({ firstMonth }: { firstMonth: string }) {
  const { t, format } = useTexts()
  const date = format.fullDate(`${firstMonth}-01`)

  return (
    <DeadEnd title={t('beforeDemo.title')} help={t('beforeDemo.help', { date })} to={paths.days}>
      {t('notFound.today')}
    </DeadEnd>
  )
}
