import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import type { NewRace, PlannedRace, Route } from '../../api/races'
import { paths } from '../../app/paths'
import { BusyButton } from '../shared/BusyButton'
import { parseNumber } from '../shared/parseNumber'
import { ProblemMessage } from '../shared/ProblemMessage'
import shared from '../shared/shared.module.css'
import { TextField } from '../shared/TextField'
import { useTexts } from '../texts'
import { RouteProfile } from './RaceChart'
import type { Sending } from './RacePage'
import styles from './RacePage.module.css'

const maxNameLength = 80

interface Props {
  adding: Sending
  onAdd: (race: NewRace) => void
  /** What was in the chosen file. Null before one is read. */
  route: Route | null
  reading: Sending
  onRead: (file: File) => void
  /** The race in intervals.icu to start from. */
  planned?: PlannedRace
}

export function NewRacePage({ adding, onAdd, route, reading, onRead, planned }: Props) {
  const { t, format } = useTexts()
  const [source, setSource] = useState<'file' | 'typed'>(planned?.distanceMeters ? 'typed' : 'file')
  const [values, setValues] = useState({
    name: planned?.name.slice(0, maxNameLength) ?? '',
    date: planned?.date ?? '',
    distance: planned?.distanceMeters ? format.number(planned.distanceMeters / 1000, 3) : '',
    ascent: '',
  })
  const [showsErrors, setShowsErrors] = useState(false)

  const kilometers = parseNumber(values.distance, 1, 200)
  const ascent = parseNumber(values.ascent, 0, 20_000)
  const errors = {
    name: values.name.trim() === '' && t('race.form.nameRequired'),
    date: values.date === '' && t('race.form.dateRequired'),
    file: source === 'file' && route === null && t('race.form.fileRequired'),
    distance: source === 'typed' && kilometers === null && t('race.form.distanceWrong'),
    ascent: source === 'typed' && ascent === null && t('race.form.ascentWrong'),
  }

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    const firstWrong = Object.entries(errors).find(([, error]) => error)?.[0]
    setShowsErrors(firstWrong !== undefined)
    if (firstWrong) {
      event.currentTarget.querySelector<HTMLInputElement>(`[name="${firstWrong}"]`)?.focus()
      return
    }

    const race = { name: values.name.trim(), date: values.date, ...(planned ? { plannedId: planned.id } : {}) }
    if (source === 'file' && route) onAdd({ ...race, distanceMeters: route.distanceMeters, heights: route.heights })
    else if (kilometers !== null && ascent !== null) {
      onAdd({ ...race, distanceMeters: Math.round(kilometers * 1000), ascentMeters: ascent })
    }
  }

  const field = (name: keyof typeof values) => ({
    name,
    value: values[name],
    required: true,
    error: (showsErrors && errors[name]) || undefined,
    onChange: (event: { target: { value: string } }) =>
      setValues(current => ({ ...current, [name]: event.target.value })),
  })

  return (
    <>
      <div className={shared.pageHeading}>
        <h1>{t('race.form.title')}</h1>
      </div>
      {planned ? <p className={styles.fromPlanned}>{t('race.planned.form')}</p> : null}
      <form className={styles.form} onSubmit={submit} noValidate>
        <TextField {...field('name')} label={t('race.form.name')} maxLength={maxNameLength} autoComplete="off" />
        <TextField {...field('date')} label={t('race.form.date')} type="date" />

        <div role="group" aria-label={t('race.form.route')} className={shared.switch}>
          <button type="button" aria-pressed={source === 'file'} onClick={() => setSource('file')}>
            {t('race.form.fromFile')}
          </button>
          <button type="button" aria-pressed={source === 'typed'} onClick={() => setSource('typed')}>
            {t('race.form.typed')}
          </button>
        </div>

        {source === 'file' ? (
          <>
            <TextField
              key="file"
              name="file"
              label={t('race.form.file')}
              hint={t('race.form.fileHint')}
              type="file"
              accept=".gpx,application/gpx+xml"
              error={(showsErrors && !reading.isSending && !reading.problem && errors.file) || undefined}
              onChange={event => {
                const file = event.target.files?.[0]
                if (file) onRead(file)
              }}
            />
            <div role="status">
              {reading.isSending ? <p>{t('race.form.reading')}</p> : null}
              {route ? (
                <>
                  <p>
                    {t('race.form.read', {
                      distance: format.distance(route.distanceMeters),
                      ascent: format.meters(route.ascentMeters),
                      descent: format.meters(route.descentMeters),
                    })}
                  </p>
                  <RouteProfile heights={route.heights} label={t('race.form.profile')} />
                </>
              ) : null}
            </div>
            {reading.problem ? <ProblemMessage problem={reading.problem} /> : null}
          </>
        ) : (
          <>
            <TextField {...field('distance')} label={t('race.form.distance')} inputMode="decimal" />
            <TextField {...field('ascent')} label={t('race.form.ascent')} inputMode="numeric" />
          </>
        )}

        {adding.problem ? <ProblemMessage problem={adding.problem} /> : null}
        <div className={shared.actions}>
          <BusyButton isBusy={adding.isSending} busyText={t('race.form.sending')}>
            {t('race.form.submit')}
          </BusyButton>
          <Link className={shared.secondary} to={paths.races}>
            {t('race.form.cancel')}
          </Link>
        </div>
      </form>
    </>
  )
}
