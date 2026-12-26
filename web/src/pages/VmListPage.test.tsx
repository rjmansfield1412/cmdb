import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { productColumn } from '../lib/viewParams'
import { fakeApi, problem } from '../test/fakeApi'
import { currentLocation, dialogGone, go, hiddenBehindDialog, renderApp } from '../test/renderApp'
import { elastic, platformTeam, redis, referenceRoutes, searchResult, summary, zoneWest } from '../test/sampleData'

const headers = () => within(screen.getByRole('table', { name: 'Virtual machines' })).getAllByRole('columnheader').map((h) => h.textContent)

const lastSearch = (api: ReturnType<typeof fakeApi>) => api.callsTo('GET /api/virtual-machines').at(-1)!.query

describe('VM list', () => {
  it('shows the default columns, with each VM linking to its page', async () => {
    const api = fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': searchResult([summary()]) })
    renderApp('/virtual-machines')

    const link = await screen.findByRole('link', { name: 'cache-01' })
    expect(link).toHaveAttribute('href', '/virtual-machines/77777777-7777-7777-7777-777777777777')
    expect(headers()).toEqual(['Name', 'Environment', 'Zone', 'Operating system', 'Owner'])
    expect(lastSearch(api).toString()).toBe('sort=Name&page=1&pageSize=50')
  })

  it('searches as you type, after a short pause, and keeps the search in the address', async () => {
    const api = fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': searchResult([summary()]) })
    const { user } = renderApp('/virtual-machines?page=3')
    await screen.findByRole('link', { name: 'cache-01' })

    await user.type(screen.getByRole('searchbox', { name: 'Search virtual machines' }), 'redis prod')

    await waitFor(() => expect(lastSearch(api).get('q')).toBe('redis prod'))
    expect(lastSearch(api).get('page')).toBe('1')
    expect(api.callsTo('GET /api/virtual-machines').filter((c) => c.query.get('q')?.startsWith('r'))).toHaveLength(1)
    expect(currentLocation()).toBe('/virtual-machines?q=redis+prod')
  })

  it('filters by zone, environment, owner, OS, product and product type', async () => {
    const api = fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': searchResult([summary()]) })
    const { user } = renderApp('/virtual-machines')
    await screen.findByRole('link', { name: 'cache-01' })

    await user.selectOptions(screen.getByLabelText('Zone'), 'US-West')
    await user.selectOptions(screen.getByLabelText('Environment'), 'Test')
    await user.selectOptions(screen.getByLabelText('Owner'), 'Platform team')
    await user.selectOptions(screen.getByLabelText('Operating system'), 'Red Hat Enterprise Linux 9.4')
    await user.selectOptions(screen.getByLabelText('Product'), 'Redis')
    await user.selectOptions(screen.getByLabelText('Product type'), 'Container platform')

    await waitFor(() => expect(lastSearch(api).get('productType')).toBe('ContainerPlatform'))
    const query = lastSearch(api)
    expect([query.get('zone'), query.get('environment'), query.get('owner'), query.get('os'), query.get('product')]).toEqual([zoneWest.id, 'Test', platformTeam.id, expect.any(String), redis.id])

    await user.click(screen.getByRole('button', { name: 'Clear filters' }))
    await waitFor(() => expect(currentLocation()).toBe('/virtual-machines'))
  })

  it('sorts by a column, then the other way', async () => {
    const api = fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': searchResult([summary()]) })
    const { user } = renderApp('/virtual-machines')
    await screen.findByRole('link', { name: 'cache-01' })

    await user.click(screen.getByRole('button', { name: 'Owner' }))
    await waitFor(() => expect(lastSearch(api).get('sort')).toBe('Owner'))
    expect(lastSearch(api).get('descending')).toBeNull()
    expect(screen.getByRole('columnheader', { name: 'Owner' })).toHaveAttribute('aria-sort', 'ascending')

    await user.click(screen.getByRole('button', { name: 'Owner' }))
    await waitFor(() => expect(lastSearch(api).get('descending')).toBe('true'))
    expect(currentLocation()).toBe('/virtual-machines?sort=Owner&desc=1')
  })

  it('pages through results', async () => {
    const api = fakeApi({
      ...referenceRoutes,
      'GET /api/virtual-machines': (r) => searchResult([summary()], { totalCount: 120, page: Number(r.query.get('page')) }),
    })
    const { user } = renderApp('/virtual-machines')
    await screen.findByText('Page 1 of 3 (120 virtual machines)')

    await user.click(screen.getByRole('button', { name: 'Next' }))

    expect(await screen.findByText('Page 2 of 3 (120 virtual machines)')).toBeInTheDocument()
    expect(lastSearch(api).get('page')).toBe('2')
  })

  it('shows prominently when a word was matched by a close spelling', async () => {
    fakeApi({
      ...referenceRoutes,
      'GET /api/virtual-machines': searchResult([summary()], { corrections: [{ term: 'elastcsearch', matches: ['ELASTICSEARCH'] }] }),
    })
    renderApp('/virtual-machines?q=elastcsearch')

    const note = await screen.findByRole('status', { name: 'Search corrections' })
    expect(note).toHaveTextContent('No exact match for “elastcsearch”. Showing results for elasticsearch.')
  })

  it('restores a view from the address, including product version columns sorted as versions', async () => {
    const api = fakeApi({
      ...referenceRoutes,
      'GET /api/virtual-machines': searchResult([summary({ productVersions: { [redis.id]: ['7.10.0', '7.2.4'] } })]),
    })
    renderApp(`/virtual-machines?q=cache&sort=Owner&desc=1&cols=name,owner,${productColumn(redis.id)}`)

    await screen.findByRole('link', { name: 'cache-01' })
    await waitFor(() => expect(headers()).toEqual(['Name', 'Owner', 'Redis']))
    const query = lastSearch(api)
    expect([query.get('q'), query.get('sort'), query.get('descending'), query.getAll('versionsOf')]).toEqual(['cache', 'Owner', 'true', [redis.id]])
    const cells = within(screen.getAllByRole('row')[1]).getAllByRole('cell')
    expect(cells[2]).toHaveTextContent('7.2.47.10.0')
    expect(within(cells[2]).getAllByRole('listitem').map((i) => i.textContent)).toEqual(['7.2.4', '7.10.0'])
  })

  it('chooses columns, keeps them in the address and remembers them for next time', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': searchResult([summary()]) })
    const { user, unmount } = renderApp('/virtual-machines')
    await screen.findByRole('link', { name: 'cache-01' })

    await user.click(screen.getByRole('button', { name: 'Columns' }))
    const dialog = await screen.findByRole('dialog', { name: 'Columns' })
    expect(within(dialog).getByRole('checkbox', { name: 'Name' })).toBeDisabled()
    await user.click(within(dialog).getByRole('checkbox', { name: 'Build' }))
    await user.click(within(dialog).getByRole('checkbox', { name: 'Owner' }))
    await user.type(within(dialog).getByRole('searchbox', { name: 'Find a product' }), 'elastc')
    await user.click(within(dialog).getByRole('checkbox', { name: 'Elasticsearch' }))
    await user.click(within(dialog).getByRole('button', { name: 'Apply' }))

    await waitFor(() => expect(headers()).toEqual(['Name', 'Environment', 'Zone', 'Operating system', 'Build', 'Elasticsearch']))
    expect(currentLocation()).toBe(`/virtual-machines?cols=name%2Cenvironment%2Czone%2Cos%2Cbuild%2C${productColumn(elastic.id).replace(':', '%3A')}`)

    unmount()
    renderApp('/virtual-machines')
    await screen.findByRole('link', { name: 'cache-01' })
    expect(headers()).toEqual(['Name', 'Environment', 'Zone', 'Operating system', 'Build', 'Elasticsearch'])
  })

  it('allows at most ten product columns', async () => {
    const products = Array.from({ length: 11 }, (_, i) => ({
      id: `aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa${String(i).padStart(2, '0')}`,
      vendor: null,
      name: `Product ${String(i).padStart(2, '0')}`,
      type: 'Other' as const,
    }))
    fakeApi({ ...referenceRoutes, 'GET /api/catalog/products': products, 'GET /api/virtual-machines': searchResult([summary()]) })
    const { user } = renderApp('/virtual-machines')
    await screen.findByRole('link', { name: 'cache-01' })

    await user.click(screen.getByRole('button', { name: 'Columns' }))
    const dialog = await screen.findByRole('dialog', { name: 'Columns' })
    for (const p of products.slice(0, 10)) await user.click(within(dialog).getByRole('checkbox', { name: p.name }))

    expect(within(dialog).getByRole('checkbox', { name: 'Product 10' })).toBeDisabled()
    expect(within(dialog).getByText('At most 10 product columns.')).toBeInTheDocument()
  })

  it('says when nothing matches, and when there are no VMs at all', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': searchResult([]) })
    const { unmount } = renderApp('/virtual-machines?q=nothing')
    expect(await screen.findByText('No virtual machines match this search.')).toBeInTheDocument()
    unmount()

    renderApp('/virtual-machines')
    expect(await screen.findByText(/no virtual machines yet/i)).toBeInTheDocument()
  })

  it('shows a search error', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': problem(400, 'Search with at most 10 words.') })
    renderApp('/virtual-machines?q=a')
    expect(await screen.findByRole('alert')).toHaveTextContent('Search with at most 10 words.')
  })
})

describe('VM list states and keyboard', () => {
  it('says when a page is past the end of the results and keeps the pager', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': (r) => searchResult([], { totalCount: 3, page: Number(r.query.get('page')) }) })
    renderApp('/virtual-machines?page=4')

    expect(await screen.findByText('This page is past the end of the results.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Previous' })).toBeEnabled()
  })

  it('shows filter lists loading, and a retry when one fails', async () => {
    let fail = true
    fakeApi({
      ...referenceRoutes,
      'GET /api/zones': () => (fail ? problem(500, 'Down') : referenceRoutes['GET /api/zones']),
      'GET /api/catalog/operating-systems': () => new Promise(() => {}),
      'GET /api/virtual-machines': searchResult([summary()]),
    })
    const { user } = renderApp('/virtual-machines')

    expect(await screen.findByText(/could not be loaded/)).toBeInTheDocument()
    expect(screen.getByLabelText('Operating system')).toBeDisabled()
    fail = false
    await user.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByRole('option', { name: 'US-West' })).toBeInTheDocument()
  })

  it('leaves the next page readable when the column picker was open during a move through the history', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': searchResult([summary()]) })
    const { user } = renderApp(['/teams', '/virtual-machines'])
    await user.click(await screen.findByRole('button', { name: 'Columns' }))
    await hiddenBehindDialog()

    go(-1)

    await dialogGone()
    expect(await screen.findByRole('heading', { level: 1, name: 'Teams' })).toBeInTheDocument()
  })

  it('shows the column picker loading products and failing to', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/catalog/products': problem(500, 'Down'), 'GET /api/virtual-machines': searchResult([summary()]) })
    const { user } = renderApp('/virtual-machines')
    await screen.findByRole('link', { name: 'cache-01' })

    await user.click(screen.getByRole('button', { name: 'Columns' }))

    expect(await within(await screen.findByRole('dialog', { name: 'Columns' })).findByRole('alert')).toHaveTextContent('Products could not be loaded')
  })

  it('sorts and opens a VM from the keyboard', async () => {
    // Tab order is checked in a real browser (Fluent's focus manager adds hidden tab stops that jsdom can't follow).
    const api = fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': searchResult([summary()]), 'GET /api/virtual-machines/:id': problem(404, 'Not found'), 'GET /api/virtual-machines/:id/history': problem(404, 'Not found') })
    const { user } = renderApp('/virtual-machines')
    await screen.findByRole('link', { name: 'cache-01' })

    screen.getByRole('button', { name: 'Owner' }).focus()
    await user.keyboard('{Enter}')
    await waitFor(() => expect(lastSearch(api).get('sort')).toBe('Owner'))

    screen.getByRole('link', { name: 'cache-01' }).focus()
    await user.keyboard('{Enter}')
    await waitFor(() => expect(currentLocation()).toBe('/virtual-machines/77777777-7777-7777-7777-777777777777'))
  })

  it('shows an optional column of applications, kept in the address and remembered', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/virtual-machines': searchResult([summary({ applications: [{ id: 'a', name: 'DTA' }, { id: 'b', name: 'Portal' }] })]) })
    const { user } = renderApp('/virtual-machines')
    await screen.findByRole('link', { name: 'cache-01' })
    expect(screen.queryByRole('link', { name: 'DTA' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Columns' }))
    await user.click(await screen.findByRole('checkbox', { name: 'Applications' }))
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByRole('link', { name: 'DTA' })).toHaveAttribute('href', '/applications/a')
    expect(headers()).toContain('Applications')
    expect(currentLocation()).toContain('applications')
    expect(localStorage.getItem('cmdb.vmColumns')).toContain('applications')
  })
})
