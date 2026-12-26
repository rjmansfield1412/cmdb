import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { InstalledSoftware, Product, VirtualMachine, VmImpact } from '../api/types'
import { fakeApi, problem, type FakeRequest } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'
import { elastic, noImpact, redis, referenceRoutes, vm } from '../test/sampleData'

const machine = vm()
const page = `/virtual-machines/${machine.id}`

function routes() {
  let current: VirtualMachine = machine
  let products: Product[] = [elastic, redis]
  const installed = (r: FakeRequest): InstalledSoftware => {
    const body = r.body as { productId: string; version: string; installPath: string | null }
    const product = products.find((p) => p.id === body.productId)!
    return { id: `sw-${current.software.length}`, productId: product.id, vendor: product.vendor, productName: product.name, productType: product.type, version: body.version, installPath: body.installPath }
  }
  return {
    ...referenceRoutes,
    'GET /api/catalog/products': () => products,
    'POST /api/catalog/products': (r: FakeRequest) => {
      const product = { id: 'cccccccc-cccc-cccc-cccc-cccccccccccc', ...(r.body as Omit<Product, 'id'>) }
      products = [...products, product]
      return product
    },
    'GET /api/virtual-machines/:id': () => current,
    'GET /api/virtual-machines/:id/impact': noImpact as VmImpact,
    'GET /api/virtual-machines/:id/history': { items: [], totalCount: 0, page: 1, pageSize: 50 },
    'POST /api/virtual-machines/:id/software': (r: FakeRequest) => {
      current = { ...current, software: [...current.software, installed(r)] }
      return current
    },
    'PUT /api/virtual-machines/:id/software/:softwareId': (r: FakeRequest) => {
      const body = r.body as { version: string; installPath: string | null }
      current = { ...current, software: current.software.map((s) => (s.id === r.params.softwareId ? { ...s, ...body } : s)) }
      return current
    },
    'DELETE /api/virtual-machines/:id/software/:softwareId': (r: FakeRequest) => {
      current = { ...current, software: current.software.filter((s) => s.id !== r.params.softwareId) }
      return current
    },
  }
}

const software = () => screen.getByRole('region', { name: 'Software' })

/** The page behind a dialog is hidden from assistive technology until the dialog closes. */
const dialogClosed = async () => {
  // Wait for the dialog to finish closing (its exit motion included), not just to be hidden, so a test can open it again.
  await waitFor(() => expect(document.querySelector('[aria-modal="true"]')).toBeNull())
  await screen.findByRole('region', { name: 'Software' }, { timeout: 4000 })
}

describe('Software on the VM page', () => {
  it('installs a product picked by typing, close matches first', async () => {
    const api = fakeApi(routes())
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(software()).getByRole('button', { name: 'Add software' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add software' })
    await user.type(within(dialog).getByRole('combobox', { name: /product/i }), 'elastcs')
    const options = await screen.findAllByRole('option')
    expect(options.map((o) => o.textContent)).toEqual(['Elasticsearch', 'Add product “elastcs”'])
    await user.click(options[0])
    await user.type(within(dialog).getByLabelText(/version/i), '8.15.0')
    await user.click(within(dialog).getByRole('button', { name: 'Install' }))
    await dialogClosed()

    expect(await within(software()).findByRole('cell', { name: '8.15.0' })).toBeInTheDocument()
    expect(api.callsTo('POST /api/virtual-machines/:id/software')[0].body).toEqual({ productId: elastic.id, version: '8.15.0', installPath: null })
  })

  it('adds a missing product on the spot and installs it', async () => {
    const api = fakeApi(routes())
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(software()).getByRole('button', { name: 'Add software' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add software' })
    await user.type(within(dialog).getByRole('combobox', { name: /product/i }), 'Rancher')
    await user.click(await screen.findByRole('option', { name: 'Add product “Rancher”' }))
    expect(within(dialog).getByLabelText(/^name/i)).toHaveValue('Rancher')
    await user.type(within(dialog).getByLabelText(/vendor/i), 'SUSE')
    await user.selectOptions(within(dialog).getByLabelText(/type/i), 'ContainerPlatform')
    await user.type(within(dialog).getByLabelText(/version/i), '2.9')
    await user.click(within(dialog).getByRole('button', { name: 'Install' }))
    await dialogClosed()

    expect(await within(software()).findByRole('cell', { name: 'Rancher' })).toBeInTheDocument()
    expect(api.callsTo('POST /api/catalog/products')[0].body).toEqual({ name: 'Rancher', vendor: 'SUSE', type: 'ContainerPlatform' })
    expect(api.callsTo('POST /api/virtual-machines/:id/software')[0].body).toMatchObject({ productId: 'cccccccc-cccc-cccc-cccc-cccccccccccc', version: '2.9' })
  })

  it('asks for a product and a version', async () => {
    const api = fakeApi(routes())
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(software()).getByRole('button', { name: 'Add software' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add software' })
    await user.click(within(dialog).getByRole('button', { name: 'Install' }))

    expect(within(dialog).getByText('Choose a product.')).toBeInTheDocument()
    expect(within(dialog).getByText('Enter the installed version.')).toBeInTheDocument()
    expect(api.callsTo('POST /api/virtual-machines/:id/software')).toHaveLength(0)
  })

  it('changes the version and path of installed software', async () => {
    const api = fakeApi(routes())
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(software()).getByRole('button', { name: 'Edit Redis 7.2.4' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit Redis' })
    const version = within(dialog).getByLabelText(/version/i)
    await user.clear(version)
    await user.type(version, '7.4.0')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    await dialogClosed()

    expect(await within(software()).findByRole('cell', { name: '7.4.0' })).toBeInTheDocument()
    expect(api.callsTo('PUT /api/virtual-machines/:id/software/:softwareId')[0].body).toEqual({ version: '7.4.0', installPath: '/opt/redis' })
  })

  it('uninstalls after asking', async () => {
    const api = fakeApi(routes())
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(software()).getByRole('button', { name: 'Uninstall Redis 7.2.4' }))
    const dialog = await screen.findByRole('alertdialog', { name: 'Uninstall Redis 7.2.4?' })
    await user.click(within(dialog).getByRole('button', { name: 'Uninstall' }))
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument())

    expect(await within(software()).findByText(/no software recorded/i)).toBeInTheDocument()
    await waitFor(() => expect(api.callsTo('DELETE /api/virtual-machines/:id/software/:softwareId')).toHaveLength(1))
  })
})

describe('Product picker keyboard use', () => {
  it('picks with the arrow keys and Enter, and goes back from a new product to the list', async () => {
    const api = fakeApi(routes())
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(software()).getByRole('button', { name: 'Add software' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add software' })
    const box = within(dialog).getByRole('combobox', { name: /product/i })
    // In a browser the dialog focuses the box when it opens; jsdom has no layout, so the dialog focuses itself.
    box.focus()
    await user.keyboard('e')
    expect(box).toHaveAttribute('aria-expanded', 'true')
    await user.keyboard('{ArrowDown}{ArrowUp}{Enter}')
    expect(box).toHaveValue('Elasticsearch')

    await user.clear(box)
    await user.type(box, 'Nginx')
    await user.keyboard('{ArrowDown}{Enter}')
    await user.click(within(dialog).getByRole('button', { name: 'Pick an existing product instead' }))
    await waitFor(() => expect(within(dialog).getByRole('combobox', { name: /product/i })).toHaveFocus())

    await user.keyboard('{Escape}')
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    await dialogClosed()
    expect(within(software()).getByRole('button', { name: 'Add software' })).toBeInTheDocument()
    expect(api.callsTo('POST /api/virtual-machines/:id/software')).toHaveLength(0)
  })
})

describe('Software errors', () => {
  it('does not add a new product twice when the install fails and is tried again', async () => {
    const base = routes()
    let failInstall = true
    const api = fakeApi({
      ...base,
      'POST /api/virtual-machines/:id/software': (r: FakeRequest) => (failInstall ? problem(400, 'Version must be at most 64 characters.') : base['POST /api/virtual-machines/:id/software'](r)),
    })
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(software()).getByRole('button', { name: 'Add software' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add software' })
    await user.type(within(dialog).getByRole('combobox', { name: /product/i }), 'Rancher')
    await user.click(await screen.findByRole('option', { name: 'Add product “Rancher”' }))
    await user.type(within(dialog).getByLabelText(/version/i), '2.9')
    await user.click(within(dialog).getByRole('button', { name: 'Install' }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('at most 64 characters')
    expect(within(dialog).getByRole('combobox', { name: /product/i })).toHaveValue('Rancher')

    failInstall = false
    await user.click(within(dialog).getByRole('button', { name: 'Install' }))
    await dialogClosed()

    expect(api.callsTo('POST /api/catalog/products')).toHaveLength(1)
    expect(api.callsTo('POST /api/virtual-machines/:id/software')).toHaveLength(2)
    await user.click(within(software()).getByRole('button', { name: 'Add software' }))
    await user.type(within(await screen.findByRole('dialog', { name: 'Add software' })).getByRole('combobox', { name: /product/i }), 'Rancher')
    expect((await screen.findAllByRole('option')).map((o) => o.textContent)).toEqual(['Rancher'])
  })

  it('offers no new product while the catalogue cannot be loaded, and can retry', async () => {
    let fail = true
    const base = routes()
    fakeApi({ ...base, 'GET /api/catalog/products': () => (fail ? problem(500, 'Database is down') : base['GET /api/catalog/products']()) })
    const { user } = renderApp(page)
    await screen.findByRole('heading', { level: 1, name: 'cache-01' })

    await user.click(within(software()).getByRole('button', { name: 'Add software' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add software' })
    expect(await within(dialog).findByText(/product list could not be loaded/)).toBeInTheDocument()
    await user.type(within(dialog).getByRole('combobox', { name: /product/i }), 'Redis')
    expect(screen.queryByRole('option')).not.toBeInTheDocument()

    fail = false
    await user.click(within(dialog).getByRole('button', { name: 'Try again' }))
    await user.type(within(dialog).getByRole('combobox', { name: /product/i }), 'x')
    await user.keyboard('{Backspace}')
    expect((await screen.findAllByRole('option')).map((o) => o.textContent)).toEqual(['Redis'])
  })

  it('mentions the review only when applications run on the VM', async () => {
    const running: VmImpact = { ...noImpact, placed: [{ id: 'a', name: 'DTA', components: [{ id: 'c', name: 'Cache', type: 'Cache', othersInEnvironment: 0 }] }] }
    let impact = running
    fakeApi({ ...routes(), 'GET /api/virtual-machines/:id/impact': () => impact })
    const first = renderApp(page)
    await screen.findByText(/DTA/)
    await first.user.click(screen.getByRole('button', { name: 'Uninstall Redis 7.2.4' }))
    expect(await screen.findByRole('alertdialog')).toHaveTextContent('Applications linked to it will be marked as needing review.')
    first.unmount()

    impact = noImpact
    const second = renderApp(page)
    await screen.findByText('No applications are recorded on this VM.')
    await second.user.click(screen.getByRole('button', { name: 'Uninstall Redis 7.2.4' }))
    expect(await screen.findByRole('alertdialog')).not.toHaveTextContent('needing review')
  })
})
