import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { fakeApi, problem, signedInUser } from '../test/fakeApi'
import { currentLocation, renderApp } from '../test/renderApp'
import { safeReturnTo } from '../lib/returnTo'

describe('Sign in', () => {
  it('shows the sign-in page to anyone signed out, then returns them to the page they asked for', async () => {
    let signedIn = false
    const api = fakeApi({
      'GET /api/session': () => (signedIn ? signedInUser : problem(401, 'Sign in first.')),
      'POST /api/session': () => {
        signedIn = true
        return signedInUser
      },
    })
    const { user } = renderApp('/zones?x=1')

    await user.type(await screen.findByLabelText(/username/i), '  rob ')
    await user.type(screen.getByLabelText(/password/i), 'hunter2')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    await waitFor(() => expect(currentLocation()).toBe('/zones?x=1'))
    expect(api.callsTo('POST /api/session').map((c) => c.body)).toEqual([{ username: 'rob' }])
  })

  it('never sends or stores the password', async () => {
    const api = fakeApi({ 'GET /api/session': problem(401, 'Sign in first.'), 'POST /api/session': signedInUser })
    const { user } = renderApp('/')

    await user.type(await screen.findByLabelText(/username/i), 'rob')
    expect(screen.getByText(/passwords are not checked yet/i)).toBeInTheDocument()
    await user.type(screen.getByLabelText(/password/i), 'hunter2-secret')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    await waitFor(() => expect(currentLocation()).toBe('/virtual-machines'))

    const sent = api.fetchMock.mock.calls.map(([input, init]) => `${String(input)} ${String(init?.body ?? '')} ${JSON.stringify(init?.headers ?? {})}`)
    expect(sent.join('\n')).not.toContain('hunter2')
    expect(JSON.stringify({ ...localStorage })).not.toContain('hunter2')
    expect(JSON.stringify({ ...sessionStorage })).not.toContain('hunter2')
  })

  it('asks for a username before sending anything', async () => {
    const api = fakeApi({ 'GET /api/session': problem(401, 'Sign in first.') })
    const { user } = renderApp('/')

    await user.click(await screen.findByRole('button', { name: 'Sign in' }))

    expect(await screen.findByText('Enter your username.')).toBeInTheDocument()
    expect(api.callsTo('POST /api/session')).toHaveLength(0)
  })

  it('shows why signing in failed', async () => {
    fakeApi({ 'GET /api/session': problem(401, 'Sign in first.'), 'POST /api/session': problem(400, 'Username must be at most 100 characters.') })
    const { user } = renderApp('/')

    await user.type(await screen.findByLabelText(/username/i), 'x')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Username must be at most 100 characters.')
  })

  it('only returns to addresses inside the app', () => {
    expect(safeReturnTo('/zones')).toBe('/zones')
    expect(safeReturnTo('//evil.example')).toBe('/virtual-machines')
    expect(safeReturnTo('https://evil.example')).toBe('/virtual-machines')
    expect(safeReturnTo(null)).toBe('/virtual-machines')
  })
})
