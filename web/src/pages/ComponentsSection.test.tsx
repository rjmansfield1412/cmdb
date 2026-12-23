import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Application } from '../api/types'
import { fakeApi, problem, type FakeAnswer } from '../test/fakeApi'
import { dialogGone, renderApp } from '../test/renderApp'
import { application, applicationResult, elastic, redis, referenceRoutes, searchResult, summary, vm, zoneEast } from '../test/sampleData'

const dta = application()
const [frontEnd, cache] = dta.components
const page = `/applications/${dta.id}`
const base = '/api/applications/:id/components'

const routes = (extra: Record<string, FakeAnswer> = {}): Record<string, FakeAnswer> => ({
  ...referenceRoutes,
  'GET /api/applications': applicationResult([]),
  'GET /api/applications/:id': dta,
  'GET /api/applications/:id/impact': { affected: [] },
  'GET /api/applications/:id/history': { items: [], totalCount: 0, page: 1, pageSize: 50 },
  ...extra,
})

const card = (name: string) => screen.findByRole('article', { name })
const dialog = (name: string) => screen.findByRole('dialog', { name })

describe('Components', () => {
  it('shows each component with its VMs, URLs and the VMs behind them', async () => {
    fakeApi(routes())
    renderApp(page)

    const web = await card('Front end')
    const vms = within(web).getByRole('table', { name: 'VMs running Front end' })
    expect(within(vms).getByRole('link', { name: 'web-01' })).toHaveAttribute('href', '/virtual-machines/vm-1')
    const [external, internal] = within(within(web).getByRole('table', { name: 'URLs of Front end' })).getAllByRole('row').slice(1)
    const link = within(external).getByRole('link', { name: 'https://dta.useast.example.com' })
    expect(link).toHaveAttribute('target', '_blank')
    expect(link).toHaveAttribute('rel', 'noopener noreferrer')
    expect(within(external).getByRole('link', { name: 'web-01' })).toBeInTheDocument()
    expect(internal).toHaveTextContent('No VMs in Test')
    expect(within(await card('Session cache')).getByText(/Redis/)).toBeInTheDocument()
  })

  it('adds, edits and removes a component', async () => {
    const api = fakeApi(routes({
      [`POST ${base}`]: dta,
      [`PUT ${base}/:componentId`]: dta,
      [`DELETE ${base}/:componentId`]: { ...dta, components: [cache] } satisfies Application,
    }))
    const { user } = renderApp(page)
    await card('Front end')

    await user.click(screen.getByRole('button', { name: 'Add component' }))
    const adding = await dialog('Add component')
    await user.click(within(adding).getByRole('button', { name: 'Save' }))
    expect(within(adding).getByText('Enter a name.')).toBeInTheDocument()
    await user.type(within(adding).getByLabelText(/^name/i), 'Search')
    await user.selectOptions(within(adding).getByLabelText(/type/i), 'Search')
    await user.type(within(adding).getByRole('combobox', { name: 'Product' }), 'elast')
    await user.click(await screen.findByRole('option', { name: 'Elasticsearch' }))
    await user.click(within(adding).getByRole('button', { name: 'Save' }))
    await dialogGone()
    expect(api.callsTo(`POST ${base}`)[0].body).toEqual({ name: 'Search', type: 'Search', productId: elastic.id })

    await user.click(await screen.findByRole('button', { name: 'Edit Session cache' }))
    const editing = await dialog('Edit Session cache')
    expect(within(editing).getByRole('combobox', { name: 'Product' })).toHaveValue('Redis')
    await user.clear(within(editing).getByRole('combobox', { name: 'Product' }))
    await user.click(within(editing).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(api.callsTo(`PUT ${base}/:componentId`)[0]?.body).toEqual({ name: 'Session cache', type: 'Cache', productId: null }))

    await dialogGone()
    await user.click(await screen.findByRole('button', { name: 'Remove Front end' }))
    const confirm = await screen.findByRole('alertdialog', { name: 'Remove Front end?' })
    expect(confirm).toHaveTextContent('1 VM and 2 URLs')
    await user.click(within(confirm).getByRole('button', { name: 'Remove' }))
    await waitFor(() => expect(screen.queryByRole('article', { name: 'Front end' })).not.toBeInTheDocument())
  })

  it('refuses a product that was typed but not picked', async () => {
    const api = fakeApi(routes())
    const { user } = renderApp(page)
    await card('Front end')
    await user.click(screen.getByRole('button', { name: 'Add component' }))
    const adding = await dialog('Add component')
    await user.type(within(adding).getByLabelText(/^name/i), 'Search')
    await user.type(within(adding).getByRole('combobox', { name: 'Product' }), 'elast')
    await user.click(within(adding).getByRole('button', { name: 'Save' }))
    expect(within(adding).getByText('Choose a product from the list, or clear the box.')).toBeInTheDocument()
    expect(api.callsTo(`POST ${base}`)).toHaveLength(0)
  })

  it('places a component on a VM in its zone, linked to software that matches its product', async () => {
    const machine = vm({
      software: [
        { id: 'sw-redis', productId: redis.id, vendor: null, productName: 'Redis', productType: 'Database', version: '7.2.4', installPath: null },
        { id: 'sw-elastic', productId: elastic.id, vendor: null, productName: 'Elasticsearch', productType: 'Database', version: '8.1', installPath: null },
      ],
    })
    const api = fakeApi(routes({
      'GET /api/virtual-machines': searchResult([summary()]),
      'GET /api/virtual-machines/:id': machine,
      [`POST ${base}/:componentId/placements`]: dta,
    }))
    const { user } = renderApp(page)
    await card('Session cache')

    await user.click(screen.getByRole('button', { name: 'Add VM to Session cache' }))
    const adding = await dialog('Add VM to Session cache')
    await user.click(within(adding).getByRole('button', { name: 'Save' }))
    expect(within(adding).getByText('Choose a virtual machine.')).toBeInTheDocument()
    await user.type(within(adding).getByRole('combobox', { name: 'Virtual machine' }), 'cache')
    await user.click(await screen.findByRole('option', { name: /cache-01.*Production/ }))
    await waitFor(() => expect(within(adding).getAllByRole('option').map((o) => o.textContent)).toEqual(['Not linked', 'Redis 7.2.4']))
    await user.selectOptions(within(adding).getByLabelText('Installed software'), 'Redis 7.2.4')
    await user.click(within(adding).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(api.callsTo(`POST ${base}/:componentId/placements`)[0]?.body).toEqual({ virtualMachineId: machine.id, installedSoftwareId: 'sw-redis' }))
    expect(api.callsTo('GET /api/virtual-machines').every((c) => c.query.get('zone') === zoneEast.id)).toBe(true)
  })

  it('changes a software link, clearing it with null, and removes a VM', async () => {
    const linked: Application = {
      ...dta,
      components: [{ ...frontEnd, placements: [{ ...frontEnd.placements[0], software: { id: 'sw-redis', productId: redis.id, productName: 'Redis', version: '7.2.4' } }] }],
    }
    const api = fakeApi(routes({
      'GET /api/applications/:id': linked,
      'GET /api/virtual-machines/:id': vm({ software: [{ id: 'sw-redis', productId: redis.id, vendor: null, productName: 'Redis', productType: 'Database', version: '7.2.4', installPath: null }] }),
      [`PUT ${base}/:componentId/placements/:placementId`]: linked,
      [`DELETE ${base}/:componentId/placements/:placementId`]: dta,
    }))
    const { user } = renderApp(page)
    await card('Front end')

    await user.click(screen.getByRole('button', { name: 'Change software on web-01' }))
    const editing = await dialog('Software on web-01')
    await waitFor(() => expect(within(editing).getByLabelText('Installed software')).toHaveValue('sw-redis'))
    await user.selectOptions(within(editing).getByLabelText('Installed software'), 'Not linked')
    await user.click(within(editing).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(api.callsTo(`PUT ${base}/:componentId/placements/:placementId`)[0]?.body).toEqual({ installedSoftwareId: null }))
    await dialogGone()

    await user.click(await screen.findByRole('button', { name: 'Remove web-01 from Front end' }))
    await user.click(within(await screen.findByRole('alertdialog', { name: 'Remove web-01?' })).getByRole('button', { name: 'Remove' }))
    await waitFor(() => expect(api.callsTo(`DELETE ${base}/:componentId/placements/:placementId`)).toHaveLength(1))
  })

  it('adds, edits and removes a URL, and shows why one is refused', async () => {
    let refuse = true
    const api = fakeApi(routes({
      [`POST ${base}/:componentId/endpoints`]: () => (refuse ? problem(400, 'External URLs in US-East must be on useast.example.com.') : dta),
      [`PUT ${base}/:componentId/endpoints/:endpointId`]: dta,
      [`DELETE ${base}/:componentId/endpoints/:endpointId`]: dta,
    }))
    const { user } = renderApp(page)
    await card('Session cache')

    await user.click(screen.getByRole('button', { name: 'Add URL to Session cache' }))
    const adding = await dialog('Add URL to Session cache')
    expect(await within(adding).findByText(/must be on useast.example.com/)).toBeInTheDocument()
    await user.type(within(adding).getByLabelText(/^url/i), 'https://dta.eu.example.com')
    await user.click(within(adding).getByRole('button', { name: 'Save' }))
    expect(await within(adding).findByRole('alert')).toHaveTextContent('External URLs in US-East must be on useast.example.com.')
    expect(within(adding).getByLabelText(/^url/i)).toHaveValue('https://dta.eu.example.com')

    refuse = false
    await user.selectOptions(within(adding).getByLabelText(/exposure/i), 'Internal')
    await user.selectOptions(within(adding).getByLabelText(/environment/i), 'Test')
    await user.click(within(adding).getByRole('button', { name: 'Save' }))
    await dialogGone()
    expect(api.callsTo(`POST ${base}/:componentId/endpoints`)[1].body).toEqual({ url: 'https://dta.eu.example.com', exposure: 'Internal', environment: 'Test', siteName: null })

    await user.click(await screen.findByRole('button', { name: 'Edit https://dta.useast.example.com' }))
    const editing = await dialog('Edit URL')
    await user.clear(within(editing).getByLabelText(/site name/i))
    await user.click(within(editing).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(api.callsTo(`PUT ${base}/:componentId/endpoints/:endpointId`)[0]?.body).toEqual({ url: 'https://dta.useast.example.com', exposure: 'External', environment: 'Production', siteName: null }))
    await dialogGone()

    await user.click(await screen.findByRole('button', { name: 'Remove https://dta.useast.example.com' }))
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Remove' }))
    await waitFor(() => expect(api.callsTo(`DELETE ${base}/:componentId/endpoints/:endpointId`)).toHaveLength(1))
  })
})
