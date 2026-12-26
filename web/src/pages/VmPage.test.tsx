import { cleanup, render, screen, waitFor, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { describe, expect, it } from 'vitest'
import { AppRoutes } from '../app/AppRoutes'
import { Providers } from '../app/Providers'
import type { AuditEntry, VirtualMachine, VmImpact } from '../api/types'
import { fakeApi, problem, type FakeRequest } from '../test/fakeApi'
import { currentLocation, dialogGone, go, hiddenBehindDialog, renderApp } from '../test/renderApp'
import { noImpact, platformTeam, referenceRoutes, rhel, tenantTeam, vm } from '../test/sampleData'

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
    'GET /api/virtual-machines/:id/impact': noImpact,
    'PUT /api/virtual-machines/:id/name': change((b) => ({ name: String(b.name) })),
    'PUT /api/virtual-machines/:id/environment': change((b) => ({ environment: b.environment as VirtualMachine['environment'] })),
    'PUT /api/virtual-machines/:id/operating-system': change((b) => ({ operatingSystem: { ...current.operatingSystem, build: b.build as string | null } })),
    'PUT /api/virtual-machines/:id/details': change((b) => ({ owner: [platformTeam, tenantTeam].find((t) => t.id === b.ownerId) ?? null, description: b.description as string | null })),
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
    expect(within(section('Zone')).queryByRole('button')).not.toBeInTheDocument()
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
    expect(owner).toHaveValue('Platform team')
    await user.clear(owner)
    await user.type(owner, 'tenant')
    await user.click(await screen.findByRole('option', { name: 'Tenant team' }))
    await user.click(within(section('Owner and description')).getByRole('button', { name: 'Save' }))
    expect(await within(section('Owner and description')).findByText('Tenant team')).toBeInTheDocument()

    expect(api.callsTo('PUT /api/virtual-machines/:id/name')[0].body).toEqual({ name: 'cache-02' })
    expect(api.callsTo('PUT /api/virtual-machines/:id/environment')[0].body).toEqual({ environment: 'Staging' })
    expect(api.callsTo('PUT /api/virtual-machines/:id/operating-system')[0].body).toEqual({ operatingSystemId: rhel.id, build: null })
    expect(api.callsTo('PUT /api/virtual-machines/:id/details')[0].body).toEqual({ ownerId: tenantTeam.id, description: 'Session cache' })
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

  it('says who deleted a VM and when, and still shows its history', async () => {
    const entry = (summary: string, action: AuditEntry['action'], itemType: AuditEntry['itemType'] = 'VirtualMachine'): AuditEntry => ({
      id: summary, at: '2026-12-21T10:00:00Z', userId: 'u', userDisplayName: 'Ann', action, itemType, itemId: machine.id, itemName: 'cache-01', virtualMachineId: machine.id, summary,
    })
    fakeApi({
      ...referenceRoutes,
      'GET /api/virtual-machines/:id': problem(404, 'Not found'),
      'GET /api/virtual-machines/:id/history': {
        items: [entry('Deleted', 'Deleted'), entry('Uninstalled Redis 7.2.4', 'Deleted', 'InstalledSoftware'), entry('Registered', 'Created')],
        totalCount: 3, page: 1, pageSize: 50,
      },
    })
    renderApp(page)

    expect(await screen.findByRole('heading', { level: 1, name: 'cache-01' })).toBeInTheDocument()
    expect(screen.getByText('This virtual machine was deleted')).toBeInTheDocument()
    expect(screen.getByText(/^Ann deleted it on 21 Dec 2026|^Ann deleted it on Dec 21, 2026/)).toBeInTheDocument()
    expect(await within(await screen.findByRole('table', { name: 'History' })).findByRole('cell', { name: 'Registered' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Delete VM' })).not.toBeInTheDocument()
  })

  it('waits for a newer history before saying a VM is gone without saying who deleted it', async () => {
    const waiting: { answer?: (value: typeof noHistory) => void } = {}
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines/:id': problem(404, 'Not found'), 'GET /api/virtual-machines/:id/history': () => (waiting.answer ? noHistory : new Promise<typeof noHistory>((resolve) => (waiting.answer = resolve))) })
    const { queryClient } = renderApp('/zones')
    queryClient.setQueryData(['vms', 'history', machine.id, 1], noHistory) // Read before the deletion.
    cleanup()
    render(
      <MemoryRouter initialEntries={[page]}>
        <Providers queryClient={queryClient}>
          <AppRoutes />
        </Providers>
      </MemoryRouter>,
    )
    expect(await screen.findByText('Looking for its history…')).toBeInTheDocument()
    expect(screen.queryByText(/no longer exists/)).not.toBeInTheDocument()
    await waitFor(() => expect(waiting.answer).toBeDefined())
    waiting.answer?.(noHistory)
    expect(await screen.findByText('This virtual machine no longer exists')).toBeInTheDocument()
  })

  it('says when there never was a VM at the address', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines/:id': problem(404, 'Not found'), 'GET /api/virtual-machines/:id/history': problem(404, 'Not found') })
    renderApp(page)

    expect(await screen.findByText('No virtual machine found at this address')).toBeInTheDocument()
    expect(screen.queryByText(/deleted/)).not.toBeInTheDocument()
  })

  it('offers a retry when the history of a deleted VM cannot be loaded', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines/:id': problem(404, 'Not found'), 'GET /api/virtual-machines/:id/history': problem(500, 'Database is down') })
    renderApp(page)

    expect(await screen.findByRole('alert')).toHaveTextContent('Database is down')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })
})

const busy: VmImpact = {
  environment: 'Production',
  placed: [
    { id: 'app-dta', name: 'DTA', components: [
      { id: 'c1', name: 'Front end', type: 'Web', othersInEnvironment: 0 },
      { id: 'c2', name: 'Session cache', type: 'Cache', othersInEnvironment: 2 },
    ] },
  ],
  indirect: [{ id: 'app-billing', name: 'Billing', through: [{ id: 'app-portal', name: 'Customer Portal' }, { id: 'app-dta', name: 'DTA' }] }],
}

describe('Applications on a VM', () => {
  it('lists the applications on it and those affected through them, with its environment', async () => {
    fakeApi(vmRoutes({ 'GET /api/virtual-machines/:id/impact': busy }))
    renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    const applications = section('Applications')
    expect(await within(applications).findByText(/if this Production VM fails/i)).toBeInTheDocument()
    expect(within(applications).getAllByRole('listitem').map((i) => i.textContent)).toEqual([
      'DTA: Front end (its only VM in Production), Session cache',
      'Billing, through Customer Portal and DTA',
    ])
    expect(within(applications).getByRole('link', { name: 'DTA' })).toHaveAttribute('href', '/applications/app-dta')
  })

  it('says when no application runs on it', async () => {
    fakeApi(vmRoutes())
    renderApp(page)
    expect(await screen.findByText('No applications are recorded on this VM.')).toBeInTheDocument()
  })

  it('lists what is affected before deleting, and offers a retry when another change got in first', async () => {
    let conflict = true
    const api = fakeApi(vmRoutes({
      'GET /api/virtual-machines/:id/impact': busy,
      'DELETE /api/virtual-machines/:id': () => (conflict ? problem(409, 'Someone else changed or deleted this item at the same time. Reload and try again.') : undefined),
      'GET /api/virtual-machines': { items: [], totalCount: 0, page: 1, pageSize: 50, corrections: [] },
    }))
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })
    await user.click(screen.getByRole('button', { name: 'Delete VM' }))
    const dialog = await screen.findByRole('alertdialog', { name: 'Delete cache-01?' })
    expect(await within(dialog).findByText('DTA: Front end (its only VM in Production), Session cache')).toBeInTheDocument()
    expect(within(dialog).getByText('Billing, through Customer Portal and DTA')).toBeInTheDocument()

    await user.type(within(dialog).getByLabelText('Type cache-01 to confirm'), 'cache-01')
    await user.click(within(dialog).getByRole('button', { name: 'Delete' }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('at the same time')
    conflict = false
    await user.click(within(dialog).getByRole('button', { name: 'Try again' }))
    await waitFor(() => expect(currentLocation()).toBe('/virtual-machines'))
    expect(api.callsTo('DELETE /api/virtual-machines/:id')).toHaveLength(2)
  })

  const changeTo = async (user: ReturnType<typeof renderApp>['user'], environment: string) => {
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })
    await user.click(within(section('Environment')).getByRole('button', { name: 'Edit environment' }))
    await user.selectOptions(within(section('Environment')).getByLabelText(/environment/i), environment)
    await user.click(within(section('Environment')).getByRole('button', { name: 'Save' }))
  }

  it('warns before changing the environment, and changes nothing when cancelled', async () => {
    const api = fakeApi(vmRoutes({ 'GET /api/virtual-machines/:id/impact': busy }))
    const { user } = renderApp(page)
    await changeTo(user, 'Staging')

    const dialog = await screen.findByRole('alertdialog', { name: 'Move cache-01 to Staging?' })
    expect(await within(dialog).findByText(/DTA: Front end/)).toBeInTheDocument()
    expect(dialog).toHaveTextContent(/stay on the VM and will be marked as needing review/)
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    await dialogGone()
    expect(within(section('Environment')).getByText('Production')).toBeInTheDocument()
    expect(api.callsTo('PUT /api/virtual-machines/:id/environment')).toHaveLength(0)

    await changeTo(user, 'Staging')
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Change environment' }))
    await dialogGone()
    expect(await within(section('Environment')).findByText('Staging')).toBeInTheDocument()
    expect(api.callsTo('PUT /api/virtual-machines/:id/environment')).toHaveLength(1)
  })

  it('still warns when the affected applications cannot be loaded', async () => {
    const api = fakeApi(vmRoutes({ 'GET /api/virtual-machines/:id/impact': problem(500, 'Database is down') }))
    const { user } = renderApp(page)
    await changeTo(user, 'Test')
    const dialog = await screen.findByRole('alertdialog')
    expect(await within(dialog).findByRole('alert')).toHaveTextContent(/affected applications could not be loaded/i)
    await user.click(within(dialog).getByRole('button', { name: 'Change environment' }))
    await waitFor(() => expect(api.callsTo('PUT /api/virtual-machines/:id/environment')).toHaveLength(1))
  })

  it('cannot be cancelled once the change is on its way', async () => {
    const waiting: { answer?: (value: VmImpact) => void } = {}
    let slow = false
    const api = fakeApi(vmRoutes({ 'GET /api/virtual-machines/:id/impact': () => (slow ? new Promise<VmImpact>((resolve) => (waiting.answer = resolve)) : noImpact) }))
    const { user } = renderApp(page)
    await screen.findByText('No applications are recorded on this VM.')
    slow = true
    await changeTo(user, 'Test')
    await user.click(within(section('Environment')).getByRole('button', { name: 'Cancel' }))
    expect(within(section('Environment')).getByRole('button', { name: 'Saving…' })).toBeInTheDocument()
    slow = false
    waiting.answer?.(noImpact)
    expect(await within(section('Environment')).findByRole('button', { name: 'Edit environment' })).toBeInTheDocument()
    expect(section('Environment')).toHaveTextContent('Test')
    expect(api.callsTo('PUT /api/virtual-machines/:id/environment')).toHaveLength(1)
  })

  it('sends a section once, however often Save is pressed', async () => {
    const waiting: { answer?: (value: VirtualMachine) => void } = {}
    const api = fakeApi(vmRoutes({ 'PUT /api/virtual-machines/:id/name': () => new Promise<VirtualMachine>((resolve) => (waiting.answer = resolve)) }))
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })
    await user.click(within(section('Name')).getByRole('button', { name: 'Edit name' }))
    await user.type(within(section('Name')).getByRole('textbox'), '2{Enter}{Enter}')
    await user.click(within(section('Name')).getByRole('button', { name: 'Saving…' }))
    waiting.answer?.({ ...machine, name: 'cache-012' })
    expect(await screen.findByRole('heading', { level: 1, name: 'cache-012' })).toBeInTheDocument()
    expect(api.callsTo('PUT /api/virtual-machines/:id/name')).toHaveLength(1)
  })

  it('says so when trying again finds no applications', async () => {
    let fail = true
    fakeApi(vmRoutes({ 'GET /api/virtual-machines/:id/impact': () => (fail ? problem(500, 'Database is down') : noImpact) }))
    const { user } = renderApp(page)
    await changeTo(user, 'Test')
    const dialog = await screen.findByRole('alertdialog')
    fail = false
    await user.click(await within(dialog).findByRole('button', { name: 'Try again' }))
    expect(await within(dialog).findByText('No applications run on it.')).toBeInTheDocument()
    expect(dialog).not.toHaveTextContent(/needing review/)
  })

  it('reads what is affected again when the delete dialog opens', async () => {
    let impact = noImpact
    fakeApi(vmRoutes({ 'GET /api/virtual-machines/:id/impact': () => impact }))
    const { user } = renderApp(page)
    await screen.findByText('No applications are recorded on this VM.')
    impact = busy // Placed by someone else since the page loaded.
    await user.click(screen.getByRole('button', { name: 'Delete VM' }))
    expect(await within(await screen.findByRole('alertdialog')).findByText(/DTA: Front end/)).toBeInTheDocument()
  })

  it('shows a refused change in the section after the warning', async () => {
    fakeApi(vmRoutes({ 'GET /api/virtual-machines/:id/impact': busy, 'PUT /api/virtual-machines/:id/environment': problem(409, 'Someone else changed it.') }))
    const { user } = renderApp(page)
    await changeTo(user, 'Test')
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Change environment' }))
    expect(await within(section('Environment')).findByRole('alert')).toHaveTextContent('Someone else changed it.')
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

describe('Moving to another VM through the browser history', () => {
  const other = vm({ id: 'vm-other', name: 'web-02' })
  const changed: string[] = []

  /** Both VMs have been opened, so both are in the cache, and the first one is on screen. */
  async function openBoth() {
    changed.length = 0
    const record = (r: FakeRequest) => {
      changed.push(r.path)
      return other
    }
    fakeApi(vmRoutes({
      'GET /api/virtual-machines/:id': (r: FakeRequest) => (r.params.id === other.id ? other : machine),
      'PUT /api/virtual-machines/:id/name': record,
      'POST /api/virtual-machines/:id/software': record,
    }))
    const { user } = renderApp([page, `/virtual-machines/${other.id}`])
    await screen.findByRole('heading', { level: 1, name: 'web-02' })
    go(-1)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })
    return user
  }

  it('closes an open form, so its values cannot be saved to the other VM', async () => {
    const user = await openBoth()
    await user.click(within(section('Name')).getByRole('button', { name: 'Edit name' }))
    await user.type(within(section('Name')).getByLabelText(/machine name/i), '-new')

    go(1)

    await screen.findByRole('heading', { level: 1, name: 'web-02' })
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    await user.click(within(section('Name')).getByRole('button', { name: 'Edit name' }))
    expect(within(section('Name')).getByLabelText(/machine name/i)).toHaveValue('web-02')
    expect(changed).toEqual([])
  })

  it.each(['Add software', 'Delete VM'])('closes the %s dialog and leaves the page readable', async (button) => {
    const user = await openBoth()
    await user.click(screen.getByRole('button', { name: button }))
    await hiddenBehindDialog()

    go(1)

    await dialogGone()
    // By role, so it fails if the page is still hidden from screen readers.
    expect(await screen.findByRole('heading', { level: 1, name: 'web-02' })).toBeInTheDocument()
    expect(changed).toEqual([])
  })
})
