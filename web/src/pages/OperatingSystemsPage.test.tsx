import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { OsEntry } from '../api/types'
import { fakeApi, problem, type FakeAnswer } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const rhel: OsEntry = {
  id: '33333333-3333-3333-3333-333333333333',
  family: 'Linux',
  vendor: 'Red Hat',
  name: 'Red Hat Enterprise Linux',
  edition: null,
  majorVersion: '9',
  minorVersion: '4',
  eolDate: '2032-05-31',
  displayName: 'Red Hat Enterprise Linux 9.4',
}

describe('Operating systems page', () => {
  it('lists OS releases with their end-of-life date', async () => {
    fakeApi({ 'GET /api/catalog/operating-systems': [rhel] })
    renderApp('/operating-systems')

    const table = await screen.findByRole('table', { name: 'Operating systems' })
    const cells = within(within(table).getAllByRole('row')[1]).getAllByRole('cell').map((c) => c.textContent)
    expect(cells.slice(0, 5)).toEqual(['Linux', 'Red Hat', 'Red Hat Enterprise Linux', '9.4', '2032-05-31'])
  })

  it('says so when there are none', async () => {
    fakeApi({ 'GET /api/catalog/operating-systems': [] })
    renderApp('/operating-systems')
    expect(await screen.findByText(/no operating systems yet/i)).toBeInTheDocument()
  })

  it('creates an OS release with every field', async () => {
    const api = fakeApi({ 'GET /api/catalog/operating-systems': [], 'POST /api/catalog/operating-systems': rhel })
    const { user } = renderApp('/operating-systems')

    await user.click(await screen.findByRole('button', { name: 'New operating system' }))
    const dialog = await screen.findByRole('dialog', { name: 'New operating system' })
    await user.selectOptions(within(dialog).getByLabelText(/family/i), 'Windows')
    await user.type(within(dialog).getByLabelText(/vendor/i), 'Microsoft')
    await user.type(within(dialog).getByLabelText(/^name/i), 'Windows Server')
    await user.type(within(dialog).getByLabelText(/edition/i), 'Datacenter')
    await user.type(within(dialog).getByLabelText(/major version/i), '2022')
    await user.type(within(dialog).getByLabelText(/end of life/i), '2031-10-14')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(api.callsTo('POST /api/catalog/operating-systems')).toHaveLength(1))
    expect(api.callsTo('POST /api/catalog/operating-systems')[0].body).toEqual({
      family: 'Windows',
      vendor: 'Microsoft',
      name: 'Windows Server',
      edition: 'Datacenter',
      majorVersion: '2022',
      minorVersion: null,
      eolDate: '2031-10-14',
    })
  })

  it('edits an OS release', async () => {
    const api = fakeApi({ 'GET /api/catalog/operating-systems': [rhel], 'PUT /api/catalog/operating-systems/:id': rhel, 'GET /api/catalog/operating-systems/:id/usage': { virtualMachines: 0, applications: 0 } })
    const { user } = renderApp('/operating-systems')

    await user.click(await screen.findByRole('button', { name: `Edit ${rhel.displayName}` }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit operating system' })
    const minor = within(dialog).getByLabelText(/minor version/i)
    await user.clear(minor)
    await user.type(minor, '5')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(api.callsTo('PUT /api/catalog/operating-systems/:id')).toHaveLength(1))
    expect(api.callsTo('PUT /api/catalog/operating-systems/:id')[0].body).toMatchObject({ minorVersion: '5', majorVersion: '9', family: 'Linux' })
  })

  it('says how many VMs use an OS release that cannot be deleted', async () => {
    fakeApi({
      'GET /api/catalog/operating-systems': [rhel],
      'DELETE /api/catalog/operating-systems/:id': problem(409, 'In use.'),
      'GET /api/virtual-machines': (r) => ({ items: [], totalCount: r.query.get('os') === rhel.id ? 1 : 0, page: 1, pageSize: 1, corrections: [] }),
    })
    const { user } = renderApp('/operating-systems')

    await user.click(await screen.findByRole('button', { name: `Delete ${rhel.displayName}` }))
    const dialog = await screen.findByRole('alertdialog')
    await user.click(within(dialog).getByRole('button', { name: 'Delete' }))

    expect(await within(dialog).findByText(/1 virtual machine uses it/)).toBeInTheDocument()
  })
})

describe('Operating systems errors', () => {
  it('shows a load error', async () => {
    fakeApi({ 'GET /api/catalog/operating-systems': problem(500, 'Database is down') })
    renderApp('/operating-systems')
    expect(await screen.findByRole('alert')).toHaveTextContent('Database is down')
  })
})

describe('Editing an OS release that is in use', () => {
  const edit = async (usage: FakeAnswer) => {
    const api = fakeApi({ 'GET /api/catalog/operating-systems': [rhel], 'GET /api/catalog/operating-systems/:id/usage': usage, 'PUT /api/catalog/operating-systems/:id': rhel })
    const { user } = renderApp('/operating-systems')
    await user.click(await screen.findByRole('button', { name: `Edit ${rhel.displayName}` }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit operating system' })
    const save = () => user.click(within(dialog).getByRole('button', { name: 'Save' }))
    const saves = () => api.callsTo('PUT /api/catalog/operating-systems/:id')
    return { user, dialog, save, saves }
  }

  it('says what uses it and asks for a yes before its version changes', async () => {
    const { user, dialog, save, saves } = await edit({ virtualMachines: 3, applications: 1 })
    expect(await within(dialog).findByText(/3 virtual machines and 1 application use it/)).toBeInTheDocument()
    expect(within(dialog).queryByRole('checkbox')).not.toBeInTheDocument()

    await user.type(within(dialog).getByLabelText(/minor version/i), '5')
    await save()
    expect(await within(dialog).findByText('Tick this to go ahead.')).toBeInTheDocument()
    expect(saves()).toHaveLength(0)

    await user.click(within(dialog).getByRole('checkbox', { name: /yes, change it for all of them/i }))
    await save()
    await waitFor(() => expect(saves()).toHaveLength(1))
  })

  it('does not ask when only the end-of-life date changes', async () => {
    const { user, dialog, save, saves } = await edit({ virtualMachines: 3, applications: 0 })
    await within(dialog).findByText(/3 virtual machines use it/)
    await user.clear(within(dialog).getByLabelText(/end of life/i))
    await save()
    await waitFor(() => expect(saves()).toHaveLength(1))
  })

  it('does not ask when nothing uses it', async () => {
    const { user, dialog, save, saves } = await edit({ virtualMachines: 0, applications: 0 })
    expect(await within(dialog).findByText('Nothing uses it yet.')).toBeInTheDocument()
    await user.type(within(dialog).getByLabelText(/minor version/i), '5')
    await save()
    await waitFor(() => expect(saves()).toHaveLength(1))
  })

  it('says when the count cannot be loaded, and still saves', async () => {
    const { user, dialog, save, saves } = await edit(problem(500, 'Database is down'))
    expect(await within(dialog).findByText(/could not check what uses it/i)).toBeInTheDocument()
    await user.type(within(dialog).getByLabelText(/minor version/i), '5')
    await save()
    await waitFor(() => expect(saves()).toHaveLength(1))
  })
})
