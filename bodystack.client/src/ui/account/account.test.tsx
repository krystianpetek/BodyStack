import { fireEvent, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { Connection, ConnectionStatus, HistoryImport } from '../../api/contract'
import { historyImports } from '../preview/fixtures'
import { renderUi } from '../test/renderUi'
import { ConnectionsPage, type ConnectionRequest } from './ConnectionsPage'
import { SignInPage } from './SignInPage'

function type(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } })
}

describe('SignInPage', () => {
  it('sends the email and password', () => {
    const onSignIn = vi.fn()
    renderUi(<SignInPage onSignIn={onSignIn} isSending={false} problem={null} />)

    type('E-mail', 'ola@example.com')
    type('Hasło', 'made-up')
    fireEvent.click(screen.getByRole('button', { name: 'Zaloguj się' }))

    expect(onSignIn).toHaveBeenCalledWith({ email: 'ola@example.com', password: 'made-up' })
  })

  it('points to the first empty field', () => {
    const onSignIn = vi.fn()
    renderUi(<SignInPage onSignIn={onSignIn} isSending={false} problem={null} />)

    type('E-mail', 'ola@example.com')
    fireEvent.click(screen.getByRole('button', { name: 'Zaloguj się' }))

    expect(onSignIn).not.toHaveBeenCalled()
    expect(screen.getByLabelText('Hasło')).toHaveFocus()
    expect(screen.getByLabelText('Hasło')).toHaveAccessibleDescription('Wpisz hasło.')
  })

  it('does not send twice', () => {
    const onSignIn = vi.fn()
    renderUi(<SignInPage onSignIn={onSignIn} isSending problem={null} />)

    type('E-mail', 'ola@example.com')
    type('Hasło', 'made-up')
    fireEvent.click(screen.getByRole('button', { name: 'Logowanie…' }))

    expect(onSignIn).not.toHaveBeenCalled()
  })

  it.each([
    ['invalid_credentials', 'That email and password do not match'],
    ['too_many_attempts', 'Too many sign-in attempts'],
  ])('explains %s', (code, text) => {
    renderUi(<SignInPage onSignIn={vi.fn()} isSending={false} problem={{ code }} />, 'en')

    expect(screen.getByRole('alert')).toHaveTextContent(text)
  })
})

describe('ConnectionsPage', () => {
  function renderConnections(
    fitatu: ConnectionStatus,
    suunto: ConnectionStatus,
    request: ConnectionRequest | null = null,
    history: HistoryImport = historyImports.none,
    intervals: Partial<Connection> = {},
  ) {
    const historyHandlers = { onStart: vi.fn(), onStop: vi.fn() }
    const handlers = {
      onConnectFitatu: vi.fn(),
      onConnectSuunto: vi.fn(),
      onConnectIntervals: vi.fn(),
      onDisconnect: vi.fn(),
    }
    renderUi(
      <ConnectionsPage
        connections={{
          status: 'ready',
          data: [
            { service: 'fitatu', status: fitatu },
            { service: 'suunto', status: suunto },
            { service: 'intervals', status: 'disconnected', ...intervals },
          ],
        }}
        request={request}
        history={{ history: { status: 'ready', data: history }, isSending: false, problem: null, ...historyHandlers }}
        {...handlers}
      />,
    )
    return { ...handlers, ...historyHandlers }
  }

  it('connects Fitatu with a username and password', () => {
    const { onConnectFitatu } = renderConnections('disconnected', 'connected')

    type('Login Fitatu', 'ola')
    type('Hasło Fitatu', 'made-up')
    fireEvent.click(screen.getByRole('button', { name: 'Połącz Fitatu' }))

    expect(onConnectFitatu).toHaveBeenCalledWith({ username: 'ola', password: 'made-up' })
  })

  it('renews an expired Suunto connection with a key', () => {
    const { onConnectSuunto } = renderConnections('connected', 'expired')

    expect(screen.getByText('Połączenie wygasło')).toBeInTheDocument()
    type('Klucz Suunto', 'made-up-token')
    fireEvent.click(screen.getByRole('button', { name: 'Połącz Suunto ponownie' }))

    expect(onConnectSuunto).toHaveBeenCalledWith({ token: 'made-up-token' })
  })

  it('says what it reads from intervals.icu before asking for the key', () => {
    const { onConnectIntervals } = renderConnections('connected', 'connected')

    expect(screen.getByText(/zapisuje u siebie tylko wagę, zjedzone kalorie i składniki, sen,/)).toBeInTheDocument()
    type('Klucz intervals.icu', 'made-up-key')
    fireEvent.click(screen.getByRole('button', { name: 'Połącz intervals.icu' }))

    expect(onConnectIntervals).toHaveBeenCalledWith({ apiKey: 'made-up-key' })
  })

  it.each([
    ['what has arrived', { arrived: ['weight', 'eaten', 'races'], isChecking: false }, 'Dotarło stąd: waga, zjedzone kalorie i planowane biegi.'],
    ['that it is looking', { arrived: [], isChecking: true }, 'Sprawdzamy, co tam jest…'],
    ['that nothing has arrived', { arrived: [], isChecking: false }, 'Nic stąd jeszcze nie dotarło.'],
  ] satisfies [string, Partial<Connection>, string][])('says %s from intervals.icu', (_, intervals, text) => {
    renderConnections('connected', 'connected', null, historyImports.none, { status: 'connected', ...intervals })
    expect(screen.getByText(text)).toBeInTheDocument()
  })

  it('disconnects a connected service and hides its form', () => {
    const { onDisconnect } = renderConnections('connected', 'connected')

    expect(screen.queryByLabelText('Login Fitatu')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Rozłącz Fitatu' }))

    expect(onDisconnect).toHaveBeenCalledWith('fitatu')
  })

  it('shows a problem next to the service it is about', () => {
    renderConnections('disconnected', 'disconnected', {
      service: 'suunto',
      isSending: false,
      problem: { code: 'connection_rejected' },
    })

    expect(within(screen.getByRole('region', { name: 'Suunto' })).getByRole('alert')).toBeInTheDocument()
    expect(within(screen.getByRole('region', { name: 'Fitatu' })).queryByRole('alert')).not.toBeInTheDocument()
  })

  it('fetches the whole history once something is connected', () => {
    const { onStart } = renderConnections('connected', 'disconnected')

    fireEvent.click(screen.getByRole('button', { name: 'Pobierz całą historię' }))

    expect(onStart).toHaveBeenCalled()
  })

  it('does not offer the history without a connection', () => {
    renderConnections('expired', 'disconnected')

    expect(screen.queryByRole('heading', { name: 'Cała historia' })).not.toBeInTheDocument()
  })

  it('shows how far the history is and stops it', () => {
    const { onStop } = renderConnections('connected', 'connected', null, historyImports.running)

    expect(screen.getByText('Pobieranie: Marzec 2026')).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Dni tego miesiąca: 12 z 31' })).toHaveValue(12)
    expect(screen.getByRole('progressbar', { name: 'Miesiące: 9 z 38' })).toHaveValue(9)
    fireEvent.click(screen.getByRole('button', { name: 'Zatrzymaj pobieranie' }))

    expect(onStop).toHaveBeenCalled()
  })

  it('does not guess how many months are left', () => {
    renderConnections('connected', 'connected', null, historyImports.looking)

    expect(screen.getAllByRole('progressbar')).toHaveLength(1)
    expect(screen.getByText(/Nie wiadomo jeszcze, ile ich jest/)).toBeInTheDocument()
  })

  it.each(['stopped', 'failed'] as const)('carries on with a history that has %s', name => {
    const { onStart } = renderConnections('connected', 'connected', null, historyImports[name])

    fireEvent.click(screen.getByRole('button', { name: 'Pobieraj dalej' }))

    expect(onStart).toHaveBeenCalled()
  })

  it('names the first days once the whole history is here', () => {
    renderConnections('connected', 'connected', null, historyImports.finished)

    expect(screen.getByText('4 listopada 2023')).toBeInTheDocument()
    expect(screen.getByText('17 lutego 2025')).toBeInTheDocument()
  })
})
