import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Product } from '../api/types'
import { fakeApi, problem } from '../test/fakeApi'
import { currentLocation, renderApp } from '../test/renderApp'

const redis: Product = { id: '44444444-4444-4444-4444-444444444444', vendor: 'Redis Ltd', name: 'Redis', type: 'Database' }
const rancher: Product = { id: '55555555-5555-5555-5555-555555555555', vendor: 'SUSE', name: 'Rancher', type: 'ContainerPlatform' }

describe('Products page', () => {
  it('lists products and filters them by type', async () => {
    const api = fakeApi({ 'GET /api/catalog/products': (r) => (r.query.get('type') === 'ContainerPlatform' ? [rancher] : [redis, rancher]) })
    const { user } = renderApp('/products')

    const table = await screen.findByRole('table', { name: 'Products' })
    expect(within(table).getAllByRole('row')).toHaveLength(3)
    expect(within(table).getByText('Container platform')).toBeInTheDocument()

    await user.selectOptions(screen.getByLabelText('Type'), 'ContainerPlatform')

    await waitFor(() => expect(within(screen.getByRole('table', { name: 'Products' })).getAllByRole('row')).toHaveLength(2))
    expect(api.callsTo('GET /api/catalog/products').at(-1)?.query.get('type')).toBe('ContainerPlatform')
    expect(currentLocation()).toBe('/products?type=ContainerPlatform')
  })

  it('says so when there are none', async () => {
    fakeApi({ 'GET /api/catalog/products': [] })
    renderApp('/products')
    expect(await screen.findByText(/no products yet/i)).toBeInTheDocument()
  })

  it('creates a product', async () => {
    const api = fakeApi({ 'GET /api/catalog/products': [], 'POST /api/catalog/products': redis })
    const { user } = renderApp('/products')

    await user.click(await screen.findByRole('button', { name: 'New product' }))
    const dialog = await screen.findByRole('dialog', { name: 'New product' })
    await user.type(within(dialog).getByLabelText(/^name/i), 'Redis')
    await user.type(within(dialog).getByLabelText(/vendor/i), 'Redis Ltd')
    await user.selectOptions(within(dialog).getByLabelText(/type/i), 'Database')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(api.callsTo('POST /api/catalog/products')).toHaveLength(1))
    expect(api.callsTo('POST /api/catalog/products')[0].body).toEqual({ name: 'Redis', vendor: 'Redis Ltd', type: 'Database' })
  })

  it('edits and deletes a product', async () => {
    const api = fakeApi({
      'GET /api/catalog/products': [redis],
      'PUT /api/catalog/products/:id': redis,
      'DELETE /api/catalog/products/:id': undefined,
    })
    const { user } = renderApp('/products')

    await user.click(await screen.findByRole('button', { name: 'Edit Redis' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit product' })
    await user.clear(within(dialog).getByLabelText(/vendor/i))
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(api.callsTo('PUT /api/catalog/products/:id')).toHaveLength(1))
    expect(api.callsTo('PUT /api/catalog/products/:id')[0].body).toEqual({ name: 'Redis', vendor: null, type: 'Database' })

    await user.click(screen.getByRole('button', { name: 'Delete Redis' }))
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(api.callsTo('DELETE /api/catalog/products/:id')).toHaveLength(1))
  })

  it('says how many VMs have a product that cannot be deleted', async () => {
    fakeApi({
      'GET /api/catalog/products': [redis],
      'DELETE /api/catalog/products/:id': problem(409, 'In use.'),
      'GET /api/virtual-machines': (r) => ({ items: [], totalCount: r.query.get('product') === redis.id ? 12 : 0, page: 1, pageSize: 1, corrections: [] }),
    })
    const { user } = renderApp('/products')

    await user.click(await screen.findByRole('button', { name: 'Delete Redis' }))
    const dialog = await screen.findByRole('alertdialog')
    await user.click(within(dialog).getByRole('button', { name: 'Delete' }))

    expect(await within(dialog).findByText(/12 virtual machines use it/)).toBeInTheDocument()
    expect(within(dialog).getByText(/Application components may use it too/)).toBeInTheDocument()
  })

  it('says a product no VM has must be used by an application component', async () => {
    fakeApi({
      'GET /api/catalog/products': [redis],
      'DELETE /api/catalog/products/:id': problem(409, 'In use.'),
      'GET /api/virtual-machines': { items: [], totalCount: 0, page: 1, pageSize: 1, corrections: [] },
    })
    const { user } = renderApp('/products')
    await user.click(await screen.findByRole('button', { name: 'Delete Redis' }))
    const dialog = await screen.findByRole('alertdialog')
    await user.click(within(dialog).getByRole('button', { name: 'Delete' }))

    expect(await within(dialog).findByText(/no virtual machine has it installed, but an application component uses it/i)).toBeInTheDocument()
    expect(within(dialog).queryByRole('link')).not.toBeInTheDocument()
  })
})

describe('Products errors and refreshes', () => {
  it('shows a load error', async () => {
    fakeApi({ 'GET /api/catalog/products': problem(500, 'Database is down') })
    renderApp('/products')
    expect(await screen.findByRole('alert')).toHaveTextContent('Database is down')
  })

  it('refreshes the audit log and the VM list after a change', async () => {
    const api = fakeApi({
      'GET /api/catalog/products': [redis],
      'PUT /api/catalog/products/:id': redis,
      'GET /api/audit': { items: [], totalCount: 0, page: 1, pageSize: 50 },
      'GET /api/users': [],
      'GET /api/zones': [],
      'GET /api/catalog/operating-systems': [],
      'GET /api/virtual-machines': { items: [], totalCount: 0, page: 1, pageSize: 50, corrections: [] },
    })
    const { user } = renderApp('/audit')
    await screen.findByText('No changes recorded yet.')
    await user.click(screen.getByRole('link', { name: 'Virtual machines' }))
    await screen.findByText(/no virtual machines yet/i)
    await user.click(screen.getByRole('link', { name: 'Products' }))
    const auditCalls = api.callsTo('GET /api/audit').length
    const vmCalls = api.callsTo('GET /api/virtual-machines').length

    await user.click(await screen.findByRole('button', { name: 'Edit Redis' }))
    await user.click(within(await screen.findByRole('dialog', { name: 'Edit product' })).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    await user.click(screen.getByRole('link', { name: 'Virtual machines' }))
    await screen.findByText(/no virtual machines yet/i)
    await user.click(screen.getByRole('link', { name: 'Audit log' }))
    await screen.findByText('No changes recorded yet.')

    await waitFor(() => expect(api.callsTo('GET /api/audit').length).toBeGreaterThan(auditCalls))
    expect(api.callsTo('GET /api/virtual-machines').length).toBeGreaterThan(vmCalls)
  })
})
