import type { Connection, DayView } from '../../api/contract'
import { paths } from '../../app/paths'
import { addDays } from '../shared/dates'
import type { Loadable } from '../shared/loadable'
import { PageHeading } from '../shared/PageHeading'
import { ProblemMessage } from '../shared/ProblemMessage'
import { useStoredView } from '../shared/useStoredView'
import { ViewSwitch } from '../shared/ViewSwitch'
import { useTexts } from '../texts'
import { DayPicture } from './DayPicture'
import { DaySentence } from './DaySentence'
import skeleton from './DaySkeleton.module.css'

interface Props {
  date: string
  day: Loadable<DayView>
  /** The last day that can be opened, usually today. */
  lastDate?: string
  /** Lets missing data be explained by a broken connection. */
  connections?: Connection[]
}

export function DayPage({ date, day, lastDate, connections }: Props) {
  const { t, format } = useTexts()
  const [view, setView] = useStoredView('app', 'picture')
  const isLast = lastDate !== undefined && date >= lastDate

  return (
    <>
      <PageHeading
        title={format.fullDay(date)}
        previous={{ label: t('day.previous'), to: paths.day(addDays(date, -1)) }}
        next={{ label: t('day.next'), to: isLast ? null : paths.day(addDays(date, 1)) }}
      >
        <ViewSwitch view={view} onChange={setView} pictureLabel={t('view.stacks')} />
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
      {day.status === 'ready' && view === 'picture' ? (
        <DayPicture key={date} day={day.data} connections={connections} />
      ) : null}
      {day.status === 'ready' && view === 'sentence' ? (
        <DaySentence key={date} day={day.data} connections={connections} />
      ) : null}
    </>
  )
}
