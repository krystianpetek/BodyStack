import { useTexts } from '../ui/texts'
import { DeadEnd } from './DeadEnd'
import { paths } from './paths'

export function NotFound() {
  const { t } = useTexts()

  return (
    <DeadEnd title={t('notFound.title')} help={t('notFound.help')} to={paths.days}>
      {t('notFound.today')}
    </DeadEnd>
  )
}
