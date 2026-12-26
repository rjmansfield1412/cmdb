import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { fakeApi, problem, signedInUser } from '../test/fakeApi'
import { currentLocation, renderApp } from '../test/renderApp'

describe('App shell', () => {
  it('opens on the VM list with the menu and the signed-in person', async () => {
    fakeApi({ 'GET /api/session': { ...signedInUser, displayName: 'Rob M' } })
    renderApp('/')

    const menu = await screen.findByRole('navigation', { name: 'Main' })
    expect(within(menu).getAllByRole('link').map((l) => l.textContent)).toEqual([
      'Virtual machines',
      'Applications',
      'Zones',
      'Operating systems',
      'Products',
      'Teams',
      'Audit log',
    ])
    expect(screen.getByText('Rob M')).toBeInTheDocument()
    await waitFor(() => expect(currentLocation()).toBe('/virtual-machines'))
  })

  it('moves through the menu with the keyboard', async () => {
    fakeApi()
    const { user } = renderApp('/virtual-machines')
    const menu = await screen.findByRole('navigation', { name: 'Main' })

    within(menu).getByRole('link', { name: 'Zones' }).focus()
    await user.keyboard('{Enter}')

    await waitFor(() => expect(currentLocation()).toBe('/zones'))
    expect(within(menu).getByRole('link', { name: 'Zones' })).toHaveAttribute('aria-current', 'page')
  })

  it('signs out and shows the sign-in page', async () => {
    let signedIn = true
    const api = fakeApi({
      'GET /api/session': () => (signedIn ? signedInUser : problem(401, 'Sign in first.')),
      'DELETE /api/session': () => {
        signedIn = false
        return undefined
      },
    })
    const { user } = renderApp('/zones')

    await user.click(await screen.findByRole('button', { name: 'Sign out' }))

    expect(await screen.findByRole('heading', { name: 'Sign in to the CMDB' })).toBeInTheDocument()
    expect(api.callsTo('DELETE /api/session')).toHaveLength(1)
  })

  it('goes to the sign-in page when the API says the session has ended', async () => {
    fakeApi({ 'GET /api/zones': problem(401, 'Sign in first.') })
    renderApp('/zones')

    expect(await screen.findByRole('heading', { name: 'Sign in to the CMDB' })).toBeInTheDocument()
    await waitFor(() => expect(currentLocation()).toBe('/sign-in?returnTo=%2Fzones'))
  })

  it('follows the dark setting of the computer', async () => {
    const original = window.matchMedia
    window.matchMedia = ((query: string) => ({
      matches: query.includes('dark'),
      media: query,
      onchange: null,
      addEventListener: () => {},
      removeEventListener: () => {},
      addListener: () => {},
      removeListener: () => {},
      dispatchEvent: () => false,
    })) as typeof window.matchMedia
    try {
      fakeApi()
      const { container } = renderApp('/virtual-machines')
      await screen.findByRole('navigation', { name: 'Main' })
      expect(container.querySelector('[data-theme]')).toHaveAttribute('data-theme', 'dark')
    } finally {
      window.matchMedia = original
    }
  })
})
