import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { AuditEntry } from '../api/types'
import { fakeApi, problem } from '../test/fakeApi'
import { currentLocation, renderApp } from '../test/renderApp'
import { platformTeam, redis, referenceRoutes } from '../test/sampleData'

const ann = { id: 'a0000000-0000-0000-0000-000000000001', username: 'ann', displayName: 'Ann' }
const rob = { id: 'a0000000-0000-0000-0000-000000000002', username: 'rob', displayName: 'Rob' }

const entry = (overrides: Partial<AuditEntry>): AuditEntry => ({
  id: crypto.randomUUID(),
  at: '2026-12-21T10:00:00Z',
  userId: rob.id,
  userDisplayName: 'Rob',
  action: 'Created',
  itemType: 'VirtualMachine',
  itemId: '77777777-7777-7777-7777-777777777777',
  itemName: 'cache-01',
  virtualMachineId: '77777777-7777-7777-7777-777777777777',
  summary: 'Registered',
  ...overrides,
})

const page = (items: AuditEntry[], totalCount = items.length, pageNumber = 1) => ({ items, totalCount, page: pageNumber, pageSize: 50 })

const lastQuery = (api: ReturnType<typeof fakeApi>) => api.callsTo('GET /api/audit').at(-1)!.query

describe('Audit log', () => {
  it('filters by applications and links to their pages', async () => {
    const api = fakeApi({
      ...referenceRoutes,
      'GET /api/users': [rob],
      'GET /api/audit': page([entry({ itemType: 'Application', itemId: 'app-1', itemName: 'DTA', virtualMachineId: null })]),
    })
    const { user } = renderApp('/audit')
    expect(await screen.findByRole('link', { name: 'DTA' })).toHaveAttribute('href', '/applications/app-1')

    await user.selectOptions(screen.getByLabelText('Item type'), 'Application')
    await waitFor(() => expect(lastQuery(api).get('itemType')).toBe('Application'))
  })

  it('filters by teams and links to the team list', async () => {
    const api = fakeApi({
      ...referenceRoutes,
      'GET /api/users': [rob],
      'GET /api/audit': page([entry({ itemType: 'Team', itemId: platformTeam.id, itemName: 'Platform team', virtualMachineId: null })]),
    })
    const { user } = renderApp('/audit')
    expect(await screen.findByRole('link', { name: 'Platform team' })).toHaveAttribute('href', '/teams')

    await user.selectOptions(screen.getByLabelText('Item type'), 'Team')
    await waitFor(() => expect(lastQuery(api).get('itemType')).toBe('Team'))
  })

  it('lists entries newest first with who, what and a link to the item', async () => {
    fakeApi({
      ...referenceRoutes,
      'GET /api/users': [ann, rob],
      'GET /api/audit': page([
        entry({ summary: 'Installed Redis 7.2.4', itemType: 'InstalledSoftware', itemName: 'Redis 7.2.4' }),
        entry({ action: 'Deleted', itemType: 'ProductCatalogEntry', itemId: 'gone', itemName: 'Memcached', virtualMachineId: null, summary: 'Deleted', userDisplayName: 'Ann' }),
        entry({ action: 'Updated', itemType: 'ProductCatalogEntry', itemId: redis.id, itemName: 'Redis', virtualMachineId: null, summary: 'Edited' }),
      ]),
    })
    renderApp('/audit')

    const table = await screen.findByRole('table', { name: 'Audit log' })
    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows.map((r) => within(r).getAllByRole('cell')[1].textContent)).toEqual(['Rob', 'Ann', 'Rob'])
    expect(within(rows[0]).getByRole('link', { name: 'Redis 7.2.4' })).toHaveAttribute('href', '/virtual-machines/77777777-7777-7777-7777-777777777777')
    expect(within(rows[1]).queryByRole('link')).not.toBeInTheDocument()
    expect(await within(rows[2]).findByRole('link', { name: 'Redis' })).toHaveAttribute('href', '/products')
    expect(within(rows[0]).getAllByRole('cell')[3]).toHaveTextContent('Installed software')
  })

  it('filters by person, action, item type and dates, keeping the filters in the address', async () => {
    const api = fakeApi({ ...referenceRoutes, 'GET /api/users': [ann, rob], 'GET /api/audit': page([entry({})]) })
    const { user } = renderApp('/audit')
    await screen.findByRole('table', { name: 'Audit log' })

    await user.selectOptions(screen.getByLabelText('Person'), 'Ann')
    await user.selectOptions(screen.getByLabelText('Action'), 'Deleted')
    await user.selectOptions(screen.getByLabelText('Item type'), 'Zone')
    await user.type(screen.getByLabelText('From'), '2026-12-01')
    await user.type(screen.getByLabelText('To'), '2026-12-21')

    await waitFor(() => expect(lastQuery(api).get('to')).toBe('2026-12-21'))
    const query = lastQuery(api)
    expect([query.get('user'), query.get('action'), query.get('itemType'), query.get('from'), query.get('page')]).toEqual([ann.id, 'Deleted', 'AvailabilityZone', '2026-12-01', '1'])
    expect(currentLocation()).toBe(`/audit?user=${ann.id}&action=Deleted&itemType=AvailabilityZone&from=2026-12-01&to=2026-12-21`)
  })

  it('pages through entries', async () => {
    const api = fakeApi({ ...referenceRoutes, 'GET /api/users': [rob], 'GET /api/audit': (r) => page([entry({})], 75, Number(r.query.get('page') ?? 1)) })
    const { user } = renderApp('/audit')

    await user.click(await screen.findByRole('button', { name: 'Next' }))

    expect(await screen.findByText('Page 2 of 2 (75 entries)')).toBeInTheDocument()
    expect(lastQuery(api).get('page')).toBe('2')
  })

  it('says when nothing matches and shows errors', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/users': [rob], 'GET /api/audit': page([]) })
    const { unmount } = renderApp('/audit?action=Deleted')
    expect(await screen.findByText('No changes match these filters.')).toBeInTheDocument()
    unmount()

    fakeApi({ ...referenceRoutes, 'GET /api/users': [rob], 'GET /api/audit': problem(400, "The 'from' date must not be after the 'to' date.") })
    renderApp('/audit?from=2026-12-21&to=2026-12-01')
    expect(await screen.findByRole('alert')).toHaveTextContent("must not be after the 'to' date")
  })
})
