import { useId, useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import type { ConnectionStatus, Problem, Weight, WeightPreview } from '../../api/contract'
import { paths } from '../../app/paths'
import { BusyButton } from '../shared/BusyButton'
import { isDate } from '../shared/dates'
import { Facts, type Fact } from '../shared/Facts'
import type { Loadable } from '../shared/loadable'
import { ProblemMessage } from '../shared/ProblemMessage'
import shared from '../shared/shared.module.css'
import { TextField } from '../shared/TextField'
import { useTexts } from '../texts'
import styles from './check.module.css'

export type DatedWeight = Pick<Weight, 'date' | 'kg'>

export type WeightChange =
  | { kind: 'save' | 'delete'; weight: DatedWeight }
  | { kind: 'import'; file: File; count: number }
  | { kind: 'refresh' }

/** The latest change somebody asked for. */
export interface WeightRequest {
  change: WeightChange
  isSending: boolean
  problem: Problem | null
}

export interface WeightFile {
  file: File
  /** Null while the file is being read, and when it could not be. */
  preview: WeightPreview | null
  problem: Problem | null
}

export interface WeightsSectionProps {
  weights: Loadable<Weight[]>
  today: string
  isDemo: boolean
  /** Undefined while it is not known. */
  intervals?: { status: ConnectionStatus; fetchedAt: string | null }
  request: WeightRequest | null
  chosenFile: WeightFile | null
  onChange: (change: WeightChange) => void
  /** Null puts the file away. */
  onChooseFile: (file: File | null) => void
}

const shortList = 7

export function WeightsSection(props: WeightsSectionProps) {
  const { weights, isDemo, request } = props
  const { t } = useTexts()
  const headingId = useId()
  const form = useRef<HTMLFormElement>(null)
  const [draft, setDraft] = useState({ date: props.today, kg: '' })
  const { format } = useTexts()

  const edit = ({ date, kg }: Weight) => {
    setDraft({ date, kg: format.number(kg, 2) })
    form.current?.querySelector<HTMLInputElement>('[name="kg"]')?.focus()
  }

  return (
    <section className={styles.weights} aria-labelledby={headingId}>
      <h2 id={headingId}>{t('weights.title')}</h2>
      <Source {...props} />
      <div className={styles.columns}>
        {isDemo ? null : (
          <div className={styles.paragraphs}>
            <Entry {...props} form={form} draft={draft} onDraft={setDraft} />
            <Import {...props} />
          </div>
        )}
        <div className={styles.paragraphs}>
          <h3>{t('weights.listTitle')}</h3>
          {isDemo ? null : <DeleteMessage request={request} onChange={props.onChange} />}
          {weights.status === 'loading' ? <p role="status">{t('weights.loading')}</p> : null}
          {weights.status === 'failed' ? <ProblemMessage problem={weights.problem} onRetry={weights.onRetry} /> : null}
          {weights.status === 'ready' ? (
            <WeightList
              weights={weights.data}
              isReadOnly={isDemo}
              onEdit={edit}
              onDelete={weight => props.onChange({ kind: 'delete', weight })}
            />
          ) : null}
        </div>
      </div>
    </section>
  )
}

/** Where the weights come from, and how to get newer ones. */
function Source({ isDemo, intervals, request, onChange }: WeightsSectionProps) {
  const { t, format } = useTexts()

  if (isDemo) return <p className={styles.intro}>{t('weights.demo')}</p>
  if (!intervals) return null
  if (intervals.status !== 'connected') {
    return (
      <div className={styles.intro}>
        <p>{t(intervals.status === 'expired' ? 'weights.expired' : 'weights.connect')}</p>
        <Link className={shared.secondary} to={paths.connections}>
          {t('weights.openConnections')}
        </Link>
      </div>
    )
  }

  const refresh = request?.change.kind === 'refresh' ? request : null
  return (
    <div className={styles.intro}>
      <p>
        {intervals.fetchedAt
          ? t('weights.from', { time: format.moment(intervals.fetchedAt) })
          : t('weights.notFetched')}{' '}
        {t('weights.ownWins')}
      </p>
      <BusyButton
        variant="secondary"
        isBusy={refresh?.isSending ?? false}
        busyText={t('weights.refreshing')}
        onClick={() => onChange({ kind: 'refresh' })}
      >
        {t('weights.refresh')}
      </BusyButton>
      {refresh?.problem ? <ProblemMessage problem={refresh.problem} /> : null}
      <p role="status">{refresh && !refresh.isSending && !refresh.problem ? t('weights.refreshed') : null}</p>
    </div>
  )
}

interface EntryProps extends WeightsSectionProps {
  form: React.RefObject<HTMLFormElement | null>
  draft: { date: string; kg: string }
  onDraft: (draft: { date: string; kg: string }) => void
}

function Entry({ today, request, onChange, form, draft, onDraft }: EntryProps) {
  const { t, format } = useTexts()
  const [showsErrors, setShowsErrors] = useState(false)
  const kg = Number(draft.kg.trim().replace(',', '.'))
  const isDateRight = isDate(draft.date) && draft.date <= today
  const isKgRight = kg >= 20 && kg <= 400
  const save = request?.change.kind === 'save' ? { ...request, weight: request.change.weight } : null

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setShowsErrors(!isDateRight || !isKgRight)
    if (isDateRight && isKgRight) onChange({ kind: 'save', weight: { date: draft.date, kg } })
    else event.currentTarget.querySelector<HTMLInputElement>(`[name="${isDateRight ? 'kg' : 'date'}"]`)?.focus()
  }

  return (
    <>
      <form ref={form} className={styles.entry} onSubmit={submit} noValidate>
        <TextField
          name="date"
          type="date"
          label={t('weights.date')}
          max={today}
          value={draft.date}
          required
          error={showsErrors && !isDateRight ? t('weights.wrongDate') : undefined}
          onChange={event => onDraft({ ...draft, date: event.target.value })}
        />
        <TextField
          name="kg"
          inputMode="decimal"
          autoComplete="off"
          label={t('weights.kg')}
          value={draft.kg}
          required
          error={showsErrors && !isKgRight ? t('weights.wrongKg') : undefined}
          onChange={event => onDraft({ ...draft, kg: event.target.value })}
        />
        <BusyButton isBusy={save?.isSending ?? false} busyText={t('weights.saving')}>
          {t('weights.save')}
        </BusyButton>
      </form>
      {save?.problem ? <ProblemMessage problem={save.problem} /> : null}
      <p className={styles.message} role="status">
        {save && !save.isSending && !save.problem
          ? t('weights.saved', { kg: format.kilograms(save.weight.kg, 2), date: format.fullDate(save.weight.date) })
          : null}
      </p>
    </>
  )
}

function DeleteMessage({ request, onChange }: Pick<WeightsSectionProps, 'request' | 'onChange'>) {
  const { t, format } = useTexts()
  const change = request?.change
  const deleted = change?.kind === 'delete' ? change.weight : null

  return (
    <>
      {deleted && request?.problem ? <ProblemMessage problem={request.problem} /> : null}
      {/* Always there, because screen readers only follow regions they already know. */}
      <div className={styles.message} role="status">
        {deleted && !request?.isSending && !request?.problem ? (
          <>
            {t('weights.deleted', { kg: format.kilograms(deleted.kg, 2), date: format.fullDate(deleted.date) })}
            <button type="button" className={shared.secondary} onClick={() => onChange({ kind: 'save', weight: deleted })}>
              {t('weights.undo')}
            </button>
          </>
        ) : null}
      </div>
    </>
  )
}

interface WeightListProps {
  weights: Weight[]
  isReadOnly: boolean
  onEdit: (weight: Weight) => void
  onDelete: (weight: Weight) => void
}

function WeightList({ weights, isReadOnly, onEdit, onDelete }: WeightListProps) {
  const { t, format } = useTexts()
  const [showsAll, setShowsAll] = useState(false)
  if (weights.length === 0) return <p>{t('weights.empty')}</p>

  const newestFirst = [...weights].reverse()
  return (
    <>
      <ul className={styles.list}>
        {(showsAll ? newestFirst : newestFirst.slice(0, shortList)).map(weight => {
          const date = format.fullDate(weight.date)
          return (
            <li key={weight.date}>
              <span>
                {date}
                <span className={styles.source}>{t(`weights.source.${weight.source}`)}</span>
              </span>
              <span className={styles.kg}>{format.kilograms(weight.kg, 2)}</span>
              {isReadOnly ? null : (
                <span className={styles.buttons}>
                  <button
                    type="button"
                    className={shared.secondary}
                    aria-label={t('weights.editOf', { date })}
                    onClick={() => onEdit(weight)}
                  >
                    {t('weights.edit')}
                  </button>
                  {/* A fetched weight would be back with the next fetch. */}
                  {weight.source === 'intervals' ? null : (
                    <button
                      type="button"
                      className={shared.secondary}
                      aria-label={t('weights.deleteOf', { date })}
                      onClick={() => onDelete(weight)}
                    >
                      {t('weights.delete')}
                    </button>
                  )}
                </span>
              )}
            </li>
          )
        })}
      </ul>
      {weights.length > shortList ? (
        <button type="button" className={shared.secondary} aria-expanded={showsAll} onClick={() => setShowsAll(!showsAll)}>
          {showsAll ? t('weights.showFewer') : t('weights.showAll', { weights: format.number(weights.length) })}
        </button>
      ) : null}
    </>
  )
}

function Import({ chosenFile, request, onChooseFile, onChange }: WeightsSectionProps) {
  const { t, format } = useTexts()
  const change = request?.change.kind === 'import' ? request.change : null
  const isDone = change && !request?.isSending && !request?.problem
  const preview = chosenFile?.preview

  return (
    <div className={`${styles.paragraphs} ${styles.file}`}>
      <h3>{t('weights.fileTitle')}</h3>
      <p>
        {t('weights.fileHelp')} <span className={styles.example}>{t('weights.fileExample')}</span>. {t('weights.fileNext')}
      </p>
      <label className={styles.fileField}>
        {t('weights.chooseFile')}
        <input
          type="file"
          accept=".csv,.txt,text/csv,text/plain"
          onChange={event => {
            onChooseFile(event.target.files?.[0] ?? null)
            // Otherwise the same file, corrected, could not be chosen again.
            event.target.value = ''
          }}
        />
      </label>
      {chosenFile?.problem ? <ProblemMessage problem={chosenFile.problem} /> : null}
      <p role="status">
        {chosenFile && !preview && !chosenFile.problem ? t('weights.reading') : null}
        {isDone && !chosenFile ? t('weights.imported', { weights: format.number(change.count) }) : null}
      </p>
      {chosenFile && preview ? (
        <Preview
          name={chosenFile.file.name}
          preview={preview}
          isSending={(change && request?.isSending) ?? false}
          problem={change ? (request?.problem ?? null) : null}
          onImport={() => onChange({ kind: 'import', file: chosenFile.file, count: preview.count })}
          onCancel={() => onChooseFile(null)}
        />
      ) : null}
    </div>
  )
}

interface PreviewProps {
  name: string
  preview: WeightPreview
  isSending: boolean
  problem: Problem | null
  onImport: () => void
  onCancel: () => void
}

function Preview({ name, preview, isSending, problem, onImport, onCancel }: PreviewProps) {
  const { t, format } = useTexts()
  const headingId = useId()
  const facts: Fact[] = [
    [t('weights.count'), format.number(preview.count)],
    [t('weights.period'), `${format.shortDate(preview.from)} – ${format.shortDate(preview.to)}`],
    [t('weights.range'), `${format.kilograms(preview.lowestKg)} – ${format.kilograms(preview.highestKg)}`],
    [t('weights.replaced'), format.number(preview.replaced)],
    [t('weights.skipped'), format.number(preview.skipped)],
  ]
  const lines = preview.skippedLines.join(', ')

  return (
    <section className={styles.preview} aria-labelledby={headingId}>
      <h4 id={headingId}>{t('weights.previewTitle', { name })}</h4>
      <Facts facts={facts} />
      {preview.skipped > 0 ? (
        <p>{t(preview.skipped > preview.skippedLines.length ? 'weights.skippedFirst' : 'weights.skippedLines', { lines })}</p>
      ) : null}
      <h4>{t('weights.newest')}</h4>
      <Facts facts={preview.newest.map(({ date, kg }) => [format.fullDate(date), format.kilograms(kg, 2)])} />
      {problem ? <ProblemMessage problem={problem} /> : null}
      <div className={shared.actions}>
        <BusyButton isBusy={isSending} busyText={t('weights.saving')} onClick={onImport}>
          {t('weights.import')}
        </BusyButton>
        <button type="button" className={shared.secondary} onClick={onCancel}>
          {t('weights.cancel')}
        </button>
      </div>
    </section>
  )
}
