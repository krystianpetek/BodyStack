import { useState } from 'react'
import { Link } from 'react-router-dom'
import type { YearView } from '../../api/year'
import { paths } from '../../app/paths'
import { plainHighlighted } from '../sentences/highlight'
import { yearDaySentence, yearFilterSentence } from '../sentences/yearSentence'
import { EatenElsewhere } from '../shared/EatenElsewhere'
import { HighlightedText } from '../shared/HighlightedText'
import type { Loadable } from '../shared/loadable'
import { ProblemMessage } from '../shared/ProblemMessage'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import { yearFilters, type YearFilter } from './yearDays'
import styles from './YearPage.module.css'
import { YearPoster } from './YearPoster'
import { YearWall } from './YearWall'

interface Props {
  /** Null for the last twelve months. */
  year: number | null
  view: Loadable<YearView>
  isDemo: boolean
  onSavePicture: (picture: Blob) => void
}

export function YearPage({ year, view, isDemo, onSavePicture }: Props) {
  const { t } = useTexts()
  const title = year === null ? t('year.lastMonths') : String(year)

  return (
    <>
      <div className={shared.pageHeading}>
        <h1>{title}</h1>
      </div>
      {view.status === 'loading' ? (
        <div role="status">
          {t('year.loading')}
          <div className={styles.skeleton} aria-hidden="true" />
        </div>
      ) : null}
      {view.status === 'failed' ? <ProblemMessage problem={view.problem} onRetry={view.onRetry} /> : null}
      {view.status === 'ready' ? (
        <>
          <YearChoice years={view.data.years} chosen={year} />
          {view.data.days.length > 0 ? (
            <Year key={year} view={view.data} isDemo={isDemo} onSavePicture={onSavePicture} />
          ) : (
            <EmptyYear isDemo={isDemo} />
          )}
        </>
      ) : null}
    </>
  )
}

function YearChoice({ years, chosen }: { years: number[]; chosen: number | null }) {
  const { t } = useTexts()
  if (years.length === 0) return null

  return (
    <nav className={styles.choice} aria-label={t('year.choose')}>
      <Link to={paths.years} aria-current={chosen === null ? 'page' : undefined}>
        {t('year.lastMonths')}
      </Link>
      {[...years].reverse().map(year => (
        <Link key={year} to={paths.year(year)} aria-current={chosen === year ? 'page' : undefined}>
          {year}
        </Link>
      ))}
    </nav>
  )
}

function Year({ view, isDemo, onSavePicture }: Omit<Props, 'view' | 'year'> & { view: YearView }) {
  const { t, format, language } = useTexts()
  const [filter, setFilter] = useState<YearFilter>('all')
  const [selected, setSelected] = useState<string | null>(null)
  const day = view.days.find(({ date }) => date === selected)
  const { averageEaten, averageBurned } = view.summary
  const answer = yearFilterSentence(view, filter, language)

  return (
    <>
      <div className={styles.reading}>
        <p className={styles.sentence}>
          <HighlightedText parts={day ? yearDaySentence(day, language) : answer} />
        </p>
        <p className={styles.hint}>
          {day ? (
            <Link className={shared.secondary} to={paths.day(day.date)}>
              {t('year.open')}
            </Link>
          ) : (
            <>
              <span className={styles.forMouse}>{t('year.help')}</span>
              <span className={styles.forTouch}>{t('year.helpTouch')}</span>
            </>
          )}
        </p>
        {/* The days read themselves out when they get the focus, so only the filters need this. */}
        <p className={shared.visuallyHidden} role="status">
          {filter === 'all' ? null : plainHighlighted(answer)}
        </p>
      </div>

      <div className={styles.filters} role="group" aria-label={t('year.filters.label')}>
        {yearFilters.map(name => (
          <button
            key={name}
            type="button"
            aria-pressed={filter === name}
            onClick={() => {
              setFilter(name)
              setSelected(null)
            }}
          >
            {t(`year.filters.${name}`)}
          </button>
        ))}
      </div>

      <YearWall view={view} filter={filter} selected={selected} onSelect={setSelected} />

      <ul className={styles.legend}>
        {(['eaten', 'burned', 'longRun', 'gap'] as const).map(name => (
          <li key={name}>
            <span className={styles[name]} aria-hidden="true" />
            {t(`year.legend.${name}`)}
          </li>
        ))}
      </ul>
      {averageEaten !== null && averageBurned !== null ? (
        <p>{t('year.average', { eaten: format.kcal(averageEaten), burned: format.kcal(averageBurned) })}</p>
      ) : null}

      <EatenElsewhere days={view.summary.eatenFromIntervals} />

      <YearPoster view={view} isDemo={isDemo} onSave={onSavePicture} />
    </>
  )
}

function EmptyYear({ isDemo }: { isDemo: boolean }) {
  const { t } = useTexts()

  return (
    <div className={styles.empty}>
      <h2>{t('year.empty')}</h2>
      {isDemo ? null : (
        <>
          <p>{t('year.emptyHelp')}</p>
          <Link className={shared.secondary} to={paths.connections}>
            {t('problems.openConnections')}
          </Link>
        </>
      )}
    </div>
  )
}
