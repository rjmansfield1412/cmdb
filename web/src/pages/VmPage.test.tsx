import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { AuditEntry, VirtualMachine } from '../api/types'
import { fakeApi, problem, type FakeRequest } from '../test/fakeApi'
import { currentLocation, renderApp } from '../test/renderApp'
import { referenceRoutes, rhel, vm, zoneWest } from '../test/sampleData'

const machine = vm()
const page = `/virtual-machines/${machine.id}`
const noHistory = { items: [], totalCount: 0, page: 1, pageSize: 50 }

function vmRoutes(extra: Record<string, unknown> = {}) {
  let current: VirtualMachine = machine
  const change = (patch: (body: Record<string, unknown>) => Partial<VirtualMachine>) => (r: FakeRequest) => {
    current = { ...current, ...patch(r.body as Record<string, unknown>) }
    return current
  }
  return {
    ...referenceRoutes,
    'GET /api/virtual-machines/:id': () => current,
    'GET /api/virtual-machines/:id/history': noHistory,
    'PUT /api/virtual-machines/:id/name': change((b) => ({ name: String(b.name) })),
    'PUT /api/virtual-machines/:id/zone': change(() => ({ zone: { id: zoneWest.id, name: zoneWest.name } })),
    'PUT /api/virtual-machines/:id/environment': change((b) => ({ environment: b.environment as VirtualMachine['environment'] })),
    'PUT /api/virtual-machines/:id/operating-system': change((b) => ({ operatingSystem: { ...current.operatingSystem, build: b.build as string | null } })),
    'PUT /api/virtual-machines/:id/details': change((b) => ({ owner: b.owner as string | null, description: b.description as string | null })),
    ...extra,
  }
}

const section = (name: string) => screen.getByRole('region', { name })

describe('VM page', () => {
  it('shows the VM, its software inventory and its sections', async () => {
    fakeApi(vmRoutes())
    renderApp(page)

    expect(await screen.findByRole('heading', { level: 1, name: 'cache-01' })).toBeInTheDocument()
    expect(within(section('Zone')).getByText('US-East')).toBeInTheDocument()
    expect(within(section('Operating system')).getByText(/Red Hat Enterprise Linux 9.4/)).toBeInTheDocument()
    expect(within(section('Operating system')).getByText(/5.14.0-427.el9/)).toBeInTheDocument()
    expect(within(section('Owner and description')).getByText('Platform team')).toBeInTheDocument()
    expect(within(section('Software')).getByRole('cell', { name: '7.2.4' })).toBeInTheDocument()
  })

  it('saves each section on its own, with its own request', async () => {
    const api = fakeApi(vmRoutes())
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(section('Name')).getByRole('button', { name: 'Edit name' }))
    const name = within(section('Name')).getByLabelText(/machine name/i)
    await user.clear(name)
    await user.type(name, 'cache-02')
    await user.click(within(section('Name')).getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'cache-02' })).toBeInTheDocument()

    await user.click(within(section('Zone')).getByRole('button', { name: 'Edit zone' }))
    await user.selectOptions(within(section('Zone')).getByLabelText(/^zone/i), 'US-West')
    await user.click(within(section('Zone')).getByRole('button', { name: 'Save' }))
    expect(await within(section('Zone')).findByText('US-West')).toBeInTheDocument()

    await user.click(within(section('Environment')).getByRole('button', { name: 'Edit environment' }))
    await user.selectOptions(within(section('Environment')).getByLabelText(/environment/i), 'Staging')
    await user.click(within(section('Environment')).getByRole('button', { name: 'Save' }))
    expect(await within(section('Environment')).findByText('Staging')).toBeInTheDocument()

    await user.click(within(section('Operating system')).getByRole('button', { name: 'Edit operating system' }))
    const build = within(section('Operating system')).getByLabelText(/build/i)
    await user.clear(build)
    await user.click(within(section('Operating system')).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(within(section('Operating system')).queryByText(/5.14.0-427.el9/)).not.toBeInTheDocument())

    await user.click(within(section('Owner and description')).getByRole('button', { name: 'Edit owner and description' }))
    const owner = within(section('Owner and description')).getByLabelText(/owner/i)
    await user.clear(owner)
    await user.type(owner, 'Cache team')
    await user.click(within(section('Owner and description')).getByRole('button', { name: 'Save' }))
    expect(await within(section('Owner and description')).findByText('Cache team')).toBeInTheDocument()

    expect(api.callsTo('PUT /api/virtual-machines/:id/name')[0].body).toEqual({ name: 'cache-02' })
    expect(api.callsTo('PUT /api/virtual-machines/:id/zone')[0].body).toEqual({ zoneId: zoneWest.id })
    expect(api.callsTo('PUT /api/virtual-machines/:id/environment')[0].body).toEqual({ environment: 'Staging' })
    expect(api.callsTo('PUT /api/virtual-machines/:id/operating-system')[0].body).toEqual({ operatingSystemId: rhel.id, build: null })
    expect(api.callsTo('PUT /api/virtual-machines/:id/details')[0].body).toEqual({ owner: 'Cache team', description: 'Session cache' })
  })

  it('shows a rejected change inside its section and keeps the form open', async () => {
    fakeApi(vmRoutes({ 'PUT /api/virtual-machines/:id/name': problem(409, "The machine name 'web-01' is already taken.") }))
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(section('Name')).getByRole('button', { name: 'Edit name' }))
    await user.clear(within(section('Name')).getByLabelText(/machine name/i))
    await user.type(within(section('Name')).getByLabelText(/machine name/i), 'web-01')
    await user.click(within(section('Name')).getByRole('button', { name: 'Save' }))

    expect(await within(section('Name')).findByRole('alert')).toHaveTextContent('already taken')
    expect(within(section('Name')).getByLabelText(/machine name/i)).toHaveValue('web-01')
  })

  it('lists the VM history, newest first as the API gives it', async () => {
    const entry = (summary: string, at: string): AuditEntry => ({
      id: summary,
      at,
      userId: 'u',
      userDisplayName: 'rob',
      action: 'Updated',
      itemType: 'VirtualMachine',
      itemId: machine.id,
      itemName: 'cache-01',
      virtualMachineId: machine.id,
      summary,
    })
    fakeApi(vmRoutes({
      'GET /api/virtual-machines/:id/history': { items: [entry('Installed Redis 7.2.4', '2026-12-21T10:00:00Z'), entry('Registered', '2026-12-20T09:00:00Z')], totalCount: 2, page: 1, pageSize: 50 },
    }))
    renderApp(page)

    const history = await screen.findByRole('table', { name: 'History' })
    const rows = within(history).getAllByRole('row').slice(1)
    expect(rows.map((r) => within(r).getAllByRole('cell')[2].textContent)).toEqual(['Installed Redis 7.2.4', 'Registered'])
    expect(within(rows[0]).getAllByRole('cell')[1]).toHaveTextContent('rob')
  })

  it('deletes a VM only once its machine name is typed', async () => {
    const api = fakeApi(vmRoutes({ 'DELETE /api/virtual-machines/:id': undefined, 'GET /api/virtual-machines': { items: [], totalCount: 0, page: 1, pageSize: 50, corrections: [] } }))
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(screen.getByRole('button', { name: 'Delete VM' }))
    const dialog = await screen.findByRole('alertdialog', { name: 'Delete cache-01?' })
    const confirm = within(dialog).getByRole('button', { name: 'Delete' })
    expect(confirm).toBeDisabled()
    await user.type(within(dialog).getByLabelText('Type cache-01 to confirm'), 'cache-0')
    expect(confirm).toBeDisabled()
    await user.type(within(dialog).getByLabelText('Type cache-01 to confirm'), '1')
    expect(confirm).toBeEnabled()
    await user.click(confirm)

    await waitFor(() => expect(currentLocation()).toBe('/virtual-machines'))
    expect(api.callsTo('DELETE /api/virtual-machines/:id')).toHaveLength(1)
  })

  it('accepts the machine name in another case', async () => {
    fakeApi(vmRoutes())
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(screen.getByRole('button', { name: 'Delete VM' }))
    const dialog = await screen.findByRole('alertdialog')
    await user.type(within(dialog).getByLabelText('Type cache-01 to confirm'), 'CACHE-01')

    expect(within(dialog).getByRole('button', { name: 'Delete' })).toBeEnabled()
  })

  it('goes back to the same search results', async () => {
    fakeApi(vmRoutes({ 'GET /api/virtual-machines': { items: [], totalCount: 0, page: 1, pageSize: 50, corrections: [] } }))
    const { user } = renderApp(['/virtual-machines?q=cache&sort=Owner', page])
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(screen.getByRole('button', { name: 'Back' }))

    await waitFor(() => expect(currentLocation()).toBe('/virtual-machines?q=cache&sort=Owner'))
  })

  it('says when the VM no longer exists', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines/:id': problem(404, 'Not found'), 'GET /api/virtual-machines/:id/history': problem(404, 'Not found') })
    renderApp(page)

    expect(await screen.findByText(/this virtual machine no longer exists/i)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'audit log' })).toHaveAttribute('href', '/audit?itemType=VirtualMachine')
  })
})

describe('VM page errors', () => {
  it('shows a server error with a retry', async () => {
    let fail = true
    fakeApi(vmRoutes({ 'GET /api/virtual-machines/:id': () => (fail ? problem(500, 'Database is down') : machine) }))
    const { user } = renderApp(page)

    expect(await screen.findByRole('alert')).toHaveTextContent('Database is down')
    fail = false
    await user.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'cache-01' })).toBeInTheDocument()
  })
})
