import { fireEvent, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { ConnectionStatus } from '../../api/contract'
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
  ) {
    const handlers = { onConnectFitatu: vi.fn(), onConnectSuunto: vi.fn(), onDisconnect: vi.fn() }
    renderUi(
      <ConnectionsPage
        connections={{
          status: 'ready',
          data: [
            { service: 'fitatu', status: fitatu },
            { service: 'suunto', status: suunto },
          ],
        }}
        request={request}
        {...handlers}
      />,
    )
    return handlers
  }

  it('connects Fitatu with a username and password', () => {
    const { onConnectFitatu } = renderConnections('disconnected', 'connected')

    type('Login Fitatu', 'ola')
    type('Hasło Fitatu', 'made-up')
    fireEvent.click(screen.getByRole('button', { name: 'Połącz Fitatu' }))

    expect(onConnectFitatu).toHaveBeenCalledWith({ username: 'ola', password: 'made-up' })
  })

  it('renews an expired Suunto connection with a token', () => {
    const { onConnectSuunto } = renderConnections('connected', 'expired')

    expect(screen.getByText('Połączenie wygasło')).toBeInTheDocument()
    type('Token Suunto', 'made-up-token')
    fireEvent.click(screen.getByRole('button', { name: 'Połącz Suunto ponownie' }))

    expect(onConnectSuunto).toHaveBeenCalledWith({ token: 'made-up-token' })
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
})
