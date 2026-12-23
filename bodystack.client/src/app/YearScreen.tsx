import { useQuery } from '@tanstack/react-query'
import { useParams } from 'react-router-dom'
import { getYear } from '../api/year'
import { useTexts } from '../ui/texts'
import { YearPage } from '../ui/year/YearPage'
import { NotFound } from './NotFound'
import { followUpdates, toLoadable } from './queries'
import { saveFile } from './saveFile'
import { usePageTitle } from './usePageTitle'
import { useSignedInAccount } from './useSignedInAccount'

/** `/years` is always the last twelve months. */
export function YearScreen() {
  const { today } = useSignedInAccount()
  const { year } = useParams()

  if (year === undefined) return <Year year={null} />
  if (!/^20\d\d$/.test(year) || year > today.slice(0, 4)) return <NotFound />
  return <Year year={Number(year)} />
}

function Year({ year }: { year: number | null }) {
  const { t } = useTexts()
  const { isDemo } = useSignedInAccount()
  const view = useQuery({ queryKey: ['year', year], queryFn: ({ signal }) => getYear(year, signal), ...followUpdates })
  usePageTitle(year === null ? t('year.lastMonths') : String(year))

  return (
    <YearPage
      year={year}
      view={toLoadable(view)}
      isDemo={isDemo}
      onSavePicture={picture => {
        const name = year ?? `${view.data?.from.slice(0, 7)}-${view.data?.to.slice(0, 7)}`
        saveFile(picture, `bodystack-${name}.png`)
      }}
    />
  )
}
