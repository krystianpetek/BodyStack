import type { Connection, DayView } from '../../api/contract'
import { paths } from '../../app/paths'
import { CanExplain } from '../explain/CanExplain'
import { Explanation } from '../explain/Explanation'
import { searchFor, type NumberName } from '../explain/numbers'
import { addDays } from '../shared/dates'
import type { Loadable } from '../shared/loadable'
import { PageHeading } from '../shared/PageHeading'
import { ProblemMessage } from '../shared/ProblemMessage'
import { useStoredView } from '../shared/useStoredView'
import { ViewSwitch } from '../shared/ViewSwitch'
import { useTexts } from '../texts'
import { useReturnToNumber } from '../explain/useReturnToNumber'
import { DayPicture } from './DayPicture'
import { DaySentence } from './DaySentence'
import skeleton from './DaySkeleton.module.css'

interface Props {
  date: string
  day: Loadable<DayView>
  /** The first day that can be opened, if there is one. */
  firstDate?: string
  /** The last day that can be opened, usually today. */
  lastDate?: string
  /** Lets missing data be explained by a broken connection. */
  connections?: Connection[]
  /** The number to explain. Null shows the whole day. */
  number?: NumberName | null
}

export function DayPage({ date, day, firstDate, lastDate, connections, number = null }: Props) {
  const { t, format } = useTexts()
  const [view, setView] = useStoredView('app', 'picture')
  useReturnToNumber(number)
  const isFirst = firstDate !== undefined && date <= firstDate
  const isLast = lastDate !== undefined && date >= lastDate

  return (
    <CanExplain value={true}>
      <PageHeading
        title={format.fullDay(date)}
        previous={{ label: t('day.previous'), to: isFirst ? null : paths.day(addDays(date, -1)) + searchFor(number) }}
        next={{ label: t('day.next'), to: isLast ? null : paths.day(addDays(date, 1)) + searchFor(number) }}
      >
        {number ? null : <ViewSwitch view={view} onChange={setView} pictureLabel={t('view.stacks')} />}
      </PageHeading>

      {day.status === 'loading' ? (
        <div role="status">
          {t('day.loading')}
          <div className={skeleton.stacks} aria-hidden="true">
            <div />
            <div />
          </div>
        </div>
      ) : null}
      {day.status === 'failed' ? <ProblemMessage problem={day.problem} onRetry={day.onRetry} /> : null}
      {/* The key closes any open details when the day or the view changes. */}
      {day.status === 'ready' && number ? <Explanation day={day.data} number={number} /> : null}
      {day.status === 'ready' && !number && view === 'picture' ? (
        <DayPicture key={date} day={day.data} connections={connections} />
      ) : null}
      {day.status === 'ready' && !number && view === 'sentence' ? (
        <DaySentence key={date} day={day.data} connections={connections} />
      ) : null}
    </CanExplain>
  )
}
