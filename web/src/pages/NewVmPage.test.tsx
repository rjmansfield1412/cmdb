import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { fakeApi, problem } from '../test/fakeApi'
import { currentLocation, renderApp } from '../test/renderApp'
import { platformTeam, referenceRoutes, rhel, vm, zoneWest } from '../test/sampleData'

describe('New VM', () => {
  it('registers a VM and opens its page', async () => {
    const created = vm({ id: '99999999-9999-9999-9999-999999999999', name: 'web-01', software: [] })
    const api = fakeApi({
      ...referenceRoutes,
      'POST /api/virtual-machines': created,
      'GET /api/virtual-machines/:id': created,
      'GET /api/virtual-machines/:id/history': { items: [], totalCount: 0, page: 1, pageSize: 50 },
    })
    const { user } = renderApp('/virtual-machines/new')

    await user.type(await screen.findByLabelText(/machine name/i), 'web-01')
    await user.selectOptions(screen.getByLabelText(/^zone/i), 'US-West')
    await user.selectOptions(screen.getByLabelText(/environment/i), 'Test')
    await user.selectOptions(screen.getByLabelText(/operating system/i), rhel.displayName)
    await user.type(screen.getByLabelText(/build/i), '5.14.0')
    await user.type(screen.getByLabelText(/owner/i), 'platf')
    await user.click(await screen.findByRole('option', { name: 'Platform team' }))
    await user.click(screen.getByRole('button', { name: 'Register VM' }))

    await waitFor(() => expect(currentLocation()).toBe(`/virtual-machines/${created.id}`))
    expect(api.callsTo('POST /api/virtual-machines')[0].body).toEqual({
      name: 'web-01',
      zoneId: zoneWest.id,
      environment: 'Test',
      operatingSystemId: rhel.id,
      operatingSystemBuild: '5.14.0',
      ownerId: platformTeam.id,
      description: null,
    })
    expect(sessionStorage.length).toBe(0)
  })

  it('shows a conflict from the API next to the form', async () => {
    fakeApi({ ...referenceRoutes, 'POST /api/virtual-machines': problem(409, "The machine name 'web-01' is already taken.") })
    const { user } = renderApp('/virtual-machines/new')

    await user.type(await screen.findByLabelText(/machine name/i), 'web-01')
    await user.selectOptions(screen.getByLabelText(/^zone/i), 'US-West')
    await user.selectOptions(screen.getByLabelText(/operating system/i), rhel.displayName)
    await user.click(screen.getByRole('button', { name: 'Register VM' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('already taken')
  })

  it('asks for the required fields before sending', async () => {
    const api = fakeApi(referenceRoutes)
    const { user } = renderApp('/virtual-machines/new')

    await user.click(await screen.findByRole('button', { name: 'Register VM' }))

    expect(await screen.findByText('Enter a machine name.')).toBeInTheDocument()
    expect(screen.getByText('Choose a zone.')).toBeInTheDocument()
    expect(screen.getByText('Choose an operating system.')).toBeInTheDocument()
    expect(api.callsTo('POST /api/virtual-machines')).toHaveLength(0)
  })

  it('keeps what was typed while a missing zone is added', async () => {
    fakeApi(referenceRoutes)
    const { user } = renderApp('/virtual-machines/new')

    await user.type(await screen.findByLabelText(/machine name/i), 'db-07')
    await user.type(screen.getByLabelText(/owner/i), 'Data team')
    await user.click(screen.getByRole('link', { name: 'Add a zone' }))
    await waitFor(() => expect(currentLocation()).toBe('/zones?returnTo=%2Fvirtual-machines%2Fnew'))

    await user.click(await screen.findByRole('link', { name: 'go back to the new virtual machine' }))

    expect(await screen.findByLabelText(/machine name/i)).toHaveValue('db-07')
    expect(screen.getByLabelText(/owner/i)).toHaveValue('Data team')
  })

  it('forgets the draft on cancel', async () => {
    fakeApi(referenceRoutes)
    const { user } = renderApp('/virtual-machines/new')

    await user.type(await screen.findByLabelText(/machine name/i), 'db-07')
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(currentLocation()).toBe('/virtual-machines'))
    expect(sessionStorage.length).toBe(0)
  })
})

describe('New VM errors', () => {
  it('shows a broken rule from the API (400) next to the form', async () => {
    fakeApi({ ...referenceRoutes, 'POST /api/virtual-machines': problem(400, 'Machine name must be at most 63 characters.') })
    const { user } = renderApp('/virtual-machines/new')

    await user.type(await screen.findByLabelText(/machine name/i), 'x'.repeat(70))
    await user.selectOptions(screen.getByLabelText(/^zone/i), 'US-West')
    await user.selectOptions(screen.getByLabelText(/operating system/i), rhel.displayName)
    await user.click(screen.getByRole('button', { name: 'Register VM' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('at most 63 characters')
  })

  it('shows when zones are still loading', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/zones': () => new Promise(() => {}) })
    renderApp('/virtual-machines/new')

    const zone = await screen.findByLabelText(/^zone/i)
    expect(zone).toBeDisabled()
    expect(zone).toHaveDisplayValue('Loading…')
  })

  it('offers a retry when zones fail to load', async () => {
    let fail = true
    fakeApi({ ...referenceRoutes, 'GET /api/zones': () => (fail ? problem(500, 'Database is down') : referenceRoutes['GET /api/zones']) })
    const { user } = renderApp('/virtual-machines/new')

    expect(await screen.findByText(/could not be loaded/)).toBeInTheDocument()
    fail = false
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    await waitFor(() => expect(screen.getByLabelText(/^zone/i)).toBeEnabled())
    expect(screen.getByRole('option', { name: 'US-West' })).toBeInTheDocument()
  })
})
