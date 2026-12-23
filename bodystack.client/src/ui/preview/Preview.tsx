import { useEffect, useState } from 'react'
import { MemoryRouter } from 'react-router-dom'
import { states } from './states'

/** With `?bare` in the address the list is hidden, for screenshots. */
const isBare = new URLSearchParams(window.location.search).has('bare')

function routeOf(state: string): string {
  if (state.startsWith('day')) return '/days'
  if (state.startsWith('month')) return '/months'
  if (state.startsWith('year')) return '/years'
  if (state.startsWith('race')) return '/races'
  if (state.startsWith('check') || state.startsWith('watch')) return '/check'
  if (state.startsWith('connections')) return '/connections'
  return '/'
}

/** Shows one state at a time, chosen from a list or by the address after `#`. */
export function Preview() {
  const [state, setState] = useState(() => window.location.hash.slice(1) || 'landing')

  useEffect(() => {
    const showHash = () => setState(window.location.hash.slice(1) || 'landing')
    window.addEventListener('hashchange', showHash)
    return () => window.removeEventListener('hashchange', showHash)
  }, [])

  return (
    <>
      {isBare ? null : (
        <label style={{ display: 'block', padding: 8, font: '14px system-ui' }}>
          State{' '}
          <select value={state} onChange={event => (window.location.hash = event.target.value)}>
            {Object.keys(states).map(name => (
              <option key={name}>{name}</option>
            ))}
          </select>
        </label>
      )}
      <MemoryRouter key={state} initialEntries={[routeOf(state)]}>
        {states[state] ?? <p>There is no state called “{state}”.</p>}
      </MemoryRouter>
    </>
  )
}
