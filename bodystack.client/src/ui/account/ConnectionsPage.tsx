import type { ReactNode } from 'react'
import type { Connection, ConnectionStatus, Problem, Service } from '../../api/contract'
import { BusyButton } from '../shared/BusyButton'
import type { Loadable } from '../shared/loadable'
import { ProblemMessage } from '../shared/ProblemMessage'
import { TextField } from '../shared/TextField'
import { useTexts } from '../texts'
import styles from './account.module.css'
import { HistorySection, type HistoryProps } from './HistorySection'
import { useFormFields } from './useFormFields'

export interface ConnectionRequest {
  service: Service
  isSending: boolean
  problem: Problem | null
}

interface Props {
  connections: Loadable<Connection[]>
  /** The latest attempt to connect or disconnect, if there was one. */
  request: ConnectionRequest | null
  history: HistoryProps
  onConnectFitatu: (credentials: { username: string; password: string }) => void
  onConnectSuunto: (credentials: { token: string }) => void
  onConnectIntervals: (credentials: { apiKey: string }) => void
  onDisconnect: (service: Service) => void
}

export function ConnectionsPage({
  connections,
  request,
  history,
  onConnectFitatu,
  onConnectSuunto,
  onConnectIntervals,
  onDisconnect,
}: Props) {
  const { t } = useTexts()

  const serviceProps = (service: Service, loaded: Connection[]) => ({
    service,
    status: loaded.find(connection => connection.service === service)?.status ?? 'disconnected',
    request: request?.service === service ? request : null,
    onDisconnect: () => onDisconnect(service),
  })

  return (
    <>
      <h1 className={styles.title}>{t('connections.title')}</h1>
      <p className={styles.help}>{t('connections.help')}</p>

      {connections.status === 'loading' ? <p role="status">{t('connections.loading')}</p> : null}
      {connections.status === 'failed' ? (
        <ProblemMessage problem={connections.problem} onRetry={connections.onRetry} />
      ) : null}
      {connections.status === 'ready' ? (
        <div className={styles.services}>
          <ServiceSection {...serviceProps('fitatu', connections.data)} name="Fitatu">
            {submitButton => <FitatuForm onConnect={onConnectFitatu}>{submitButton}</FitatuForm>}
          </ServiceSection>
          <ServiceSection {...serviceProps('suunto', connections.data)} name="Suunto">
            {submitButton => <SuuntoForm onConnect={onConnectSuunto}>{submitButton}</SuuntoForm>}
          </ServiceSection>
          <ServiceSection
            {...serviceProps('intervals', connections.data)}
            name="intervals.icu"
            note={t('connections.intervalsReads')}
            arrived={<ArrivedLine connection={connections.data.find(({ service }) => service === 'intervals')} />}
          >
            {submitButton => <IntervalsForm onConnect={onConnectIntervals}>{submitButton}</IntervalsForm>}
          </ServiceSection>
          {connections.data.some(({ service, status }) => service !== 'intervals' && status === 'connected') ? (
            <HistorySection {...history} />
          ) : null}
        </div>
      ) : null}
    </>
  )
}

interface ServiceSectionProps {
  service: Service
  name: string
  /** What the app reads there, and what it does with it. */
  note?: string
  /** What has come from there. */
  arrived?: ReactNode
  status: ConnectionStatus
  request: ConnectionRequest | null
  onDisconnect: () => void
  /** Renders the form, which is shown until the service is connected. */
  children: (submitButton: ReactNode) => ReactNode
}

function ServiceSection({ service, name, note, arrived, status, request, onDisconnect, children }: ServiceSectionProps) {
  const { t } = useTexts()
  const isSending = request?.isSending ?? false
  const headingId = `connection-${service}`

  return (
    <section className={styles.service} aria-labelledby={headingId}>
      <div className={styles.serviceHeading}>
        <h2 id={headingId}>{name}</h2>
        <p className={styles.status}>
          <StatusIcon status={status} />
          {t(`connections.status.${status}`)}
        </p>
      </div>
      <p>{t(`connections.${service}.${status}`)}</p>
      {arrived}
      {note ? <p>{note}</p> : null}
      {request?.problem ? <ProblemMessage problem={request.problem} /> : null}
      {status === 'connected' ? (
        <BusyButton
          variant="secondary"
          isBusy={isSending}
          busyText={t('connections.disconnecting')}
          onClick={onDisconnect}
        >
          {t('connections.disconnect', { service: name })}
        </BusyButton>
      ) : (
        children(
          <BusyButton isBusy={isSending} busyText={t('connections.connecting')}>
            {t(status === 'expired' ? 'connections.reconnect' : 'connections.connect', { service: name })}
          </BusyButton>,
        )
      )}
    </section>
  )
}

/** Tells at a glance what the account really gives. */
function ArrivedLine({ connection }: { connection: Connection | undefined }) {
  const { t, format } = useTexts()
  const { arrived, isChecking } = connection ?? {}
  if (!arrived) return null
  if (arrived.length > 0) {
    return (
      <p>
        <strong>{t('connections.arrived.some', { what: format.list(arrived.map(what => t(`connections.arrived.${what}`))) })}</strong>
      </p>
    )
  }
  return (
    <p>
      <strong>{t(isChecking ? 'connections.arrived.waiting' : 'connections.arrived.nothing')}</strong>
    </p>
  )
}

const iconPaths: Record<ConnectionStatus, string> = {
  connected: 'm5.5 10.5 3 3 6-7',
  expired: 'M10 5.5v5M10 14v.5',
  disconnected: 'M6 10h8',
}

function StatusIcon({ status }: { status: ConnectionStatus }) {
  return (
    <svg viewBox="0 0 20 20" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
      <circle cx="10" cy="10" r="8.5" strokeDasharray={status === 'connected' ? undefined : '3 3'} />
      <path d={iconPaths[status]} strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  )
}

interface FormProps<T> {
  onConnect: (credentials: T) => void
  children: ReactNode
}

function FitatuForm({ onConnect, children }: FormProps<{ username: string; password: string }>) {
  const { t } = useTexts()
  const { submit, field } = useFormFields({ username: '', password: '' }, onConnect)

  return (
    <form className={styles.form} onSubmit={submit} noValidate>
      <TextField
        {...field('username', t('connections.usernameRequired'))}
        label={t('connections.username')}
        autoComplete="off"
        autoCapitalize="none"
        spellCheck={false}
      />
      <TextField
        {...field('password', t('connections.passwordRequired'))}
        label={t('connections.password')}
        type="password"
        autoComplete="off"
      />
      {children}
    </form>
  )
}

function IntervalsForm({ onConnect, children }: FormProps<{ apiKey: string }>) {
  const { t } = useTexts()
  const { submit, field } = useFormFields({ apiKey: '' }, onConnect)

  return (
    <form className={styles.form} onSubmit={submit} noValidate>
      <TextField
        {...field('apiKey', t('connections.apiKeyRequired'))}
        label={t('connections.apiKey')}
        hint={t('connections.apiKeyHint')}
        type="password"
        autoComplete="off"
      />
      {children}
    </form>
  )
}

function SuuntoForm({ onConnect, children }: FormProps<{ token: string }>) {
  const { t } = useTexts()
  const { submit, field } = useFormFields({ token: '' }, onConnect)

  return (
    <form className={styles.form} onSubmit={submit} noValidate>
      <TextField
        {...field('token', t('connections.tokenRequired'))}
        label={t('connections.token')}
        hint={t('connections.tokenHint')}
        type="password"
        autoComplete="off"
      />
      {children}
    </form>
  )
}
