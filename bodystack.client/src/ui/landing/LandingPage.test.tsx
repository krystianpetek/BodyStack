import { act, fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { renderUi, stubSystemTheme } from '../test/renderUi'
import { LandingPage } from './LandingPage'

describe('LandingPage', () => {
  let changeSystemTheme: (isDark: boolean) => void

  beforeEach(() => {
    localStorage.clear()
    delete document.documentElement.dataset.theme
    changeSystemTheme = stubSystemTheme(false)
  })

  it('starts the example as a sentence and switches to stacks', () => {
    renderUi(<LandingPage onOpenDemo={vi.fn()} />)
    expect(screen.getByRole('button', { name: /kcal zjedzonych/ })).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Stosy' }))
    expect(screen.getByRole('button', { name: /Spoczynek/ })).toBeInTheDocument()
  })

  it('opens the demo and links to signing in and the code', () => {
    const onOpenDemo = vi.fn()
    renderUi(<LandingPage onOpenDemo={onOpenDemo} />)

    fireEvent.click(screen.getByRole('button', { name: 'Otwórz demo' }))

    expect(onOpenDemo).toHaveBeenCalledOnce()
    expect(screen.getByRole('link', { name: 'Zaloguj się' })).toHaveAttribute('href', '/sign-in')
    expect(screen.getByRole('link', { name: 'Zobacz kod' })).toHaveAttribute(
      'href',
      'https://github.com/krystianpetek/BodyStack',
    )
  })

  it('changes the language', () => {
    renderUi(<LandingPage onOpenDemo={vi.fn()} />)

    fireEvent.click(screen.getByRole('button', { name: 'EN, English' }))

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Food and movement on one scale')
  })

  it('follows the system theme until the person chooses one', () => {
    renderUi(<LandingPage onOpenDemo={vi.fn()} />)
    act(() => changeSystemTheme(true))
    expect(document.documentElement.dataset.theme).toBeUndefined()

    fireEvent.click(screen.getByRole('button', { name: 'Włącz jasny motyw' }))
    expect(document.documentElement.dataset.theme).toBe('light')

    act(() => changeSystemTheme(false))
    act(() => changeSystemTheme(true))
    expect(screen.getByRole('button', { name: 'Włącz ciemny motyw' })).toBeInTheDocument()
  })
})
