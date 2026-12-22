import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Zone } from '../api/types'
import { fakeApi, problem } from '../test/fakeApi'
import { currentLocation, dialogGone, renderApp } from '../test/renderApp'

const south: Zone = { id: '11111111-1111-1111-1111-111111111111', name: 'US-South', description: 'Dallas', externalDomain: 'ussouth.example.com' }
const east: Zone = { id: '22222222-2222-2222-2222-222222222222', name: 'US-East', description: null, externalDomain: null }

describe('Zones page', () => {
  it('lists zones', async () => {
    fakeApi({ 'GET /api/zones': [east, south] })
    renderApp('/zones')

    const table = await screen.findByRole('table', { name: 'Zones' })
    expect(within(table).getAllByRole('row').slice(1).map((r) => within(r).getAllByRole('cell')[0].textContent)).toEqual(['US-East', 'US-South'])
    expect(within(table).getByText('Dallas')).toBeInTheDocument()
  })

  it('says so when there are no zones yet', async () => {
    fakeApi({ 'GET /api/zones': [] })
    renderApp('/zones')

    expect(await screen.findByText(/no zones yet/i)).toBeInTheDocument()
  })

  it('shows an error and tries again', async () => {
    let fail = true
    fakeApi({ 'GET /api/zones': () => (fail ? problem(500, 'Database is down') : [east]) })
    const { user } = renderApp('/zones')

    expect(await screen.findByRole('alert')).toHaveTextContent('Database is down')
    fail = false
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('table', { name: 'Zones' })).toBeInTheDocument()
  })

  it('creates a zone', async () => {
    const zones: Zone[] = []
    const api = fakeApi({
      'GET /api/zones': () => zones,
      'POST /api/zones': (r) => {
        const zone = { id: south.id, externalDomain: null, ...(r.body as { name: string; description: string | null }) }
        zones.push(zone)
        return zone
      },
    })
    const { user } = renderApp('/zones')

    await user.click(await screen.findByRole('button', { name: 'New zone' }))
    const dialog = await screen.findByRole('dialog', { name: 'New zone' })
    await user.type(within(dialog).getByLabelText(/^name/i), 'US-South')
    await user.type(within(dialog).getByLabelText(/description/i), 'Dallas')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('cell', { name: 'US-South' })).toBeInTheDocument()
    expect(api.callsTo('POST /api/zones')[0].body).toEqual({ name: 'US-South', description: 'Dallas' })
    await dialogGone()
  })

  it('shows a conflict in the form and keeps what was typed', async () => {
    fakeApi({ 'GET /api/zones': [south], 'POST /api/zones': problem(409, "The name 'US-South' is already taken.") })
    const { user } = renderApp('/zones')

    await user.click(await screen.findByRole('button', { name: 'New zone' }))
    const dialog = await screen.findByRole('dialog', { name: 'New zone' })
    await user.type(within(dialog).getByLabelText(/^name/i), 'us-south')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('already taken')
    expect(within(dialog).getByLabelText(/^name/i)).toHaveValue('us-south')
  })

  it('edits a zone', async () => {
    const api = fakeApi({ 'GET /api/zones': [south], 'PUT /api/zones/:id': (r) => ({ id: r.params.id, ...(r.body as object) }) })
    const { user } = renderApp('/zones')

    await user.click(await screen.findByRole('button', { name: 'Edit US-South' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit zone' })
    const name = within(dialog).getByLabelText(/^name/i)
    await user.clear(name)
    await user.type(name, 'US-South-2')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(api.callsTo('PUT /api/zones/:id')).toHaveLength(1))
    expect(api.callsTo('PUT /api/zones/:id')[0]).toMatchObject({ path: `/api/zones/${south.id}`, body: { name: 'US-South-2', description: 'Dallas' } })
  })

  it('deletes a zone after asking', async () => {
    let zones = [south, east]
    const api = fakeApi({
      'GET /api/zones': () => zones,
      'DELETE /api/zones/:id': (r) => {
        zones = zones.filter((z) => z.id !== r.params.id)
        return undefined
      },
    })
    const { user } = renderApp('/zones')

    await user.click(await screen.findByRole('button', { name: 'Delete US-East' }))
    const dialog = await screen.findByRole('alertdialog', { name: 'Delete US-East?' })
    await user.click(within(dialog).getByRole('button', { name: 'Delete' }))

    await waitFor(() => expect(screen.queryByRole('cell', { name: 'US-East' })).not.toBeInTheDocument())
    expect(api.callsTo('DELETE /api/zones/:id')).toHaveLength(1)
  })

  it('says how many VMs use a zone that cannot be deleted, and links to them', async () => {
    fakeApi({
      'GET /api/zones': [south],
      'DELETE /api/zones/:id': problem(409, 'The zone is in use.'),
      'GET /api/applications': { items: [], totalCount: 0, page: 1, pageSize: 1, corrections: [] },
      'GET /api/virtual-machines': (r) => ({ items: [], totalCount: r.query.get('zone') === south.id ? 3 : 0, page: 1, pageSize: 1, corrections: [] }),
    })
    const { user } = renderApp('/zones')

    await user.click(await screen.findByRole('button', { name: 'Delete US-South' }))
    const dialog = await screen.findByRole('alertdialog')
    await user.click(within(dialog).getByRole('button', { name: 'Delete' }))

    expect(await within(dialog).findByText(/3 virtual machines use it/)).toBeInTheDocument()
    await user.click(within(dialog).getByRole('link', { name: 'Show them' }))
    await waitFor(() => expect(currentLocation()).toBe(`/virtual-machines?zone=${south.id}`))
  })
})

describe('External domain of a zone', () => {
  const inZones = async (user: ReturnType<typeof renderApp>['user'], button: string, title: string) => {
    await user.click(await screen.findByRole('button', { name: button }))
    return screen.findByRole('dialog', { name: title })
  }

  it('is listed, changed and cleared on its own', async () => {
    let zone = south
    const api = fakeApi({
      'GET /api/zones': () => [zone],
      'PUT /api/zones/:id/external-domain': (r) => (zone = { ...zone, ...(r.body as { externalDomain: string | null }) }),
    })
    const { user } = renderApp('/zones')
    expect(await screen.findByRole('cell', { name: 'ussouth.example.com' })).toBeInTheDocument()

    let dialog = await inZones(user, 'Edit US-South', 'Edit zone')
    await user.clear(within(dialog).getByLabelText(/external domain/i))
    await user.type(within(dialog).getByLabelText(/external domain/i), 'south.example.com')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('cell', { name: 'south.example.com' })).toBeInTheDocument()

    await dialogGone()
    dialog = await inZones(user, 'Edit US-South', 'Edit zone')
    await user.clear(within(dialog).getByLabelText(/external domain/i))
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('cell', { name: 'south.example.com' })).not.toBeInTheDocument())
    expect(api.callsTo('PUT /api/zones/:id/external-domain').map((c) => c.body)).toEqual([{ externalDomain: 'south.example.com' }, { externalDomain: null }])
    expect(api.callsTo('PUT /api/zones/:id')).toHaveLength(0)
  })

  it('stays open while saving, so a late answer cannot land in another zone', async () => {
    const waiting: { answer?: (value: Zone) => void } = {}
    const api = fakeApi({ 'GET /api/zones': [south], 'POST /api/zones': () => new Promise<Zone>((resolve) => (waiting.answer = resolve)) })
    const { user } = renderApp('/zones')
    await screen.findByRole('cell', { name: 'US-South' })
    const dialog = await inZones(user, 'New zone', 'New zone')
    await user.type(within(dialog).getByLabelText(/^name/i), 'US-East ')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    await user.keyboard('{Escape}')
    expect(within(dialog).getByRole('button', { name: 'Saving…' })).toBeInTheDocument()
    waiting.answer?.({ ...east, externalDomain: null })
    await dialogGone()
    expect(api.callsTo('POST /api/zones')[0].body).toMatchObject({ name: 'US-East' })
  })

  it('keeps a new zone whose domain was refused, so trying again does not create it twice', async () => {
    let zones: Zone[] = []
    let refuse = true
    const api = fakeApi({
      'GET /api/zones': () => zones,
      'POST /api/zones': () => {
        zones = [{ ...east }]
        return zones[0]
      },
      'PUT /api/zones/:id/external-domain': () => (refuse ? problem(409, "eu.example.com is already the external domain of 'EU'.") : { ...east, externalDomain: 'eu.example.com' }),
    })
    const { user } = renderApp('/zones')
    const dialog = await inZones(user, 'New zone', 'New zone')
    await user.type(within(dialog).getByLabelText(/^name/i), 'US-East')
    await user.type(within(dialog).getByLabelText(/external domain/i), 'eu.example.com')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('alert')).toHaveTextContent(/The zone is saved, but not its external domain.*already the external domain/)

    refuse = false
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await dialogGone()
    expect(api.callsTo('POST /api/zones')).toHaveLength(1)
    expect(api.callsTo('PUT /api/zones/:id')).toHaveLength(0)
    expect(api.callsTo('PUT /api/zones/:id/external-domain')).toHaveLength(2)
  })
})

describe('A zone in use by applications', () => {
  const tryDelete = async (vms: number, applications: number) => {
    fakeApi({
      'GET /api/zones': [south],
      'DELETE /api/zones/:id': problem(409, 'The zone is in use.'),
      'GET /api/virtual-machines': { items: [], totalCount: vms, page: 1, pageSize: 1, corrections: [] },
      'GET /api/applications': (r) => ({ items: [], totalCount: r.query.get('zone') === south.id ? applications : 99, page: 1, pageSize: 1, corrections: [] }),
    })
    const { user } = renderApp('/zones')
    await user.click(await screen.findByRole('button', { name: 'Delete US-South' }))
    const dialog = await screen.findByRole('alertdialog')
    await user.click(within(dialog).getByRole('button', { name: 'Delete' }))
    return { user, dialog }
  }

  it('counts both, with a link to each', async () => {
    const { user, dialog } = await tryDelete(3, 1)
    expect(await within(dialog).findByText(/3 virtual machines and 1 application use it/)).toBeInTheDocument()
    expect(within(dialog).getByRole('link', { name: 'Show the virtual machines' })).toBeInTheDocument()
    await user.click(within(dialog).getByRole('link', { name: 'Show the applications' }))
    await waitFor(() => expect(currentLocation()).toBe(`/applications?zone=${south.id}`))
  })

  it('links only to the applications when no VM uses it', async () => {
    const { dialog } = await tryDelete(0, 2)
    expect(await within(dialog).findByText(/2 applications use it/)).toBeInTheDocument()
    expect(within(dialog).getByRole('link', { name: 'Show them' })).toHaveAttribute('href', `/applications?zone=${south.id}`)
  })
})

describe('Return link', () => {
  it('only links back to addresses inside the app', async () => {
    fakeApi({ 'GET /api/zones': [south] })
    renderApp('/zones?returnTo=%2F%09%2Fevil.example')
    await screen.findByRole('table', { name: 'Zones' })
    expect(screen.queryByRole('link', { name: /go back/ })).not.toBeInTheDocument()
  })
})
