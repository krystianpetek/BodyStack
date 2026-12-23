import { memo, useState } from 'react'
import { createPortal, flushSync } from 'react-dom'
import type { YearView } from '../../api/year'
import { BusyButton } from '../shared/BusyButton'
import shared from '../shared/shared.module.css'
import { useTexts } from '../texts'
import { drawPoster, paintPoster, posterFont, posterHeight, posterWidth, type PosterShape } from './poster'
import './print.css'
import styles from './YearPage.module.css'

type Paper = 'A4' | 'A3'

interface Props {
  view: YearView
  isDemo: boolean
  onSave: (picture: Blob) => void
}

/** The last twelve months are a calendar year too when it is December. */
function isCalendarYear({ from, to }: YearView): boolean {
  return from.slice(0, 4) === to.slice(0, 4)
}

/** The year as a picture to download, and as the only thing on the printed page. */
export const YearPoster = memo(function YearPoster({ view, isDemo, onSave }: Props) {
  const { t, format } = useTexts()
  const [paper, setPaper] = useState<Paper>('A4')
  const [state, setState] = useState<'idle' | 'drawing' | 'failed'>('idle')

  const { deficit, surplus, longRuns, gaps } = view.summary
  const shapes = drawPoster(view, {
      title: isCalendarYear(view) ? view.from.slice(0, 4) : `${format.month(view.from.slice(0, 7))} \u2013 ${format.month(view.to.slice(0, 7))}`,
      counts: t('year.poster.counts', { deficit, surplus, longRuns, gaps }),
      monthName: format.shortMonth,
      legend: {
        eaten: t('year.legend.eaten'),
        burned: t('year.legend.burned'),
        longRun: t('year.legend.longRun'),
        gap: t('year.legend.gap'),
      },
      footer: isDemo ? t('year.poster.sampleData') : null,
  })

  const download = async () => {
    setState('drawing')
    try {
      onSave(await paintPoster(shapes))
      setState('idle')
    } catch {
      setState('failed')
    }
  }

  const print = (nextPaper: Paper) => {
    // The page size has to be in place before the print window opens.
    flushSync(() => setPaper(nextPaper))
    window.print()
  }

  return (
    <section className={styles.poster}>
      <h2>{t('year.poster.title')}</h2>
      <p>{t('year.poster.help')}</p>
      <div className={shared.actions}>
        <BusyButton isBusy={state === 'drawing'} busyText={t('year.poster.drawing')} onClick={() => void download()}>
          {t('year.poster.download')}
        </BusyButton>
        {(['A4', 'A3'] as const).map(name => (
          <button key={name} type="button" className={shared.secondary} onClick={() => print(name)}>
            {t('year.poster.print', { paper: name })}
          </button>
        ))}
      </div>
      {state === 'failed' ? <p role="alert">{t('year.poster.failed')}</p> : null}
      {createPortal(<PrintedPoster shapes={shapes} paper={paper} />, document.body)}
    </section>
  )
})

function PrintedPoster({ shapes, paper }: { shapes: PosterShape[]; paper: Paper }) {
  return (
    <svg
      className={`bodystack-poster bodystack-poster-${paper}`}
      viewBox={`0 0 ${posterWidth} ${posterHeight}`}
      fontFamily={posterFont}
      aria-hidden="true"
    >
      {shapes.map((shape, index) =>
        shape.kind === 'text' ? (
          <text key={index} x={shape.x} y={shape.y} fontSize={shape.size} fontWeight={shape.weight} fill={shape.color}>
            {shape.text}
          </text>
        ) : (
          <rect
            key={index}
            x={shape.x}
            y={shape.y}
            width={shape.width}
            height={shape.height}
            {...(shape.kind === 'box'
              ? { fill: shape.color }
              : { fill: 'none', stroke: shape.color, strokeWidth: 2, strokeDasharray: '7 5' })}
          />
        ),
      )}
    </svg>
  )
}
