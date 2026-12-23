import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { fakeApi, problem } from '../test/fakeApi'
import { currentLocation, renderApp } from '../test/renderApp'
import { application, applicationResult, applicationSummary, referenceRoutes, tenantTeam, zoneEast, zoneWest } from '../test/sampleData'

const lastSearch = (api: ReturnType<typeof fakeApi>) => api.callsTo('GET /api/applications').at(-1)!.query
const rows = () => within(screen.getByRole('table', { name: 'Applications' })).getAllByRole('row').slice(1).map((r) => within(r).getAllByRole('cell').map((c) => c.textContent))

describe('Applications list', () => {
  it('shows one row per zone, with a badge on those that need review', async () => {
    const api = fakeApi({
      ...referenceRoutes,
      'GET /api/applications': applicationResult([
        applicationSummary(),
        applicationSummary({ id: 'west', zoneId: zoneWest.id, zoneName: 'US-West', owner: null, needsReview: true }),
      ]),
    })
    renderApp('/applications')

    expect(await screen.findAllByRole('link', { name: 'DTA' })).toHaveLength(2)
    expect(rows()).toEqual([
      ['DTA', 'US-East', 'Tenant team', '2', ''],
      ['DTA', 'US-West', '', '2', 'Needs review'],
    ])
    expect(screen.getAllByRole('link', { name: 'DTA' })[1]).toHaveAttribute('href', '/applications/west')
    expect(lastSearch(api).toString()).toBe('sort=Name&page=1&pageSize=50')
  })

  it('searches as you type, shows corrections and keeps the search in the address', async () => {
    const api = fakeApi({
      ...referenceRoutes,
      'GET /api/applications': (r) =>
        applicationResult([applicationSummary()], { corrections: r.query.get('q') ? [{ term: 'biling', matches: ['BILLING'] }] : [] }),
    })
    const { user } = renderApp('/applications?page=2')
    await screen.findByRole('link', { name: 'DTA' })

    await user.type(screen.getByRole('searchbox', { name: 'Search applications' }), 'biling')

    expect(await screen.findByRole('status', { name: 'Search corrections' })).toHaveTextContent('No exact match for “biling”. Showing results for billing.')
    expect(lastSearch(api).get('page')).toBe('1')
    expect(currentLocation()).toBe('/applications?q=biling')
  })

  it('filters by zone, owner, environment and review, then clears', async () => {
    const api = fakeApi({ ...referenceRoutes, 'GET /api/applications': applicationResult([applicationSummary()]) })
    const { user } = renderApp('/applications')
    await screen.findByRole('link', { name: 'DTA' })

    await user.selectOptions(screen.getByLabelText('Zone'), 'US-East')
    await user.selectOptions(screen.getByLabelText('Environment'), 'Test')
    await user.selectOptions(screen.getByLabelText('Owner'), 'Tenant team')
    await user.selectOptions(screen.getByLabelText('Review'), 'Needs review')

    await waitFor(() => expect(lastSearch(api).get('needsReview')).toBe('true'))
    expect([lastSearch(api).get('zone'), lastSearch(api).get('environment'), lastSearch(api).get('owner')]).toEqual([zoneEast.id, 'Test', tenantTeam.id])
    expect(currentLocation()).toContain(`owner=${tenantTeam.id}`)

    await user.selectOptions(screen.getByLabelText('Review'), 'No review needed')
    await waitFor(() => expect(lastSearch(api).get('needsReview')).toBe('false'))
    await user.click(screen.getByRole('button', { name: 'Clear filters' }))
    await waitFor(() => expect(currentLocation()).toBe('/applications'))
  })

  it('sorts and pages, reading the view from the address', async () => {
    const api = fakeApi({ ...referenceRoutes, 'GET /api/applications': (r) => applicationResult([applicationSummary()], { totalCount: 120, page: Number(r.query.get('page')) }) })
    const { user } = renderApp(`/applications?sort=Zone&desc=1&page=2&zone=${zoneEast.id}`)
    await screen.findByRole('link', { name: 'DTA' })
    expect(lastSearch(api).toString()).toBe(`zone=${zoneEast.id}&sort=Zone&descending=true&page=2&pageSize=50`)

    await user.click(screen.getByRole('button', { name: 'Next' }))
    await waitFor(() => expect(lastSearch(api).get('page')).toBe('3'))
    await user.click(screen.getByRole('button', { name: 'Owner' }))
    await waitFor(() => expect(currentLocation()).toBe(`/applications?zone=${zoneEast.id}&sort=Owner`))
  })

  it('returns to the same results from an application', async () => {
    fakeApi({ ...referenceRoutes, 'GET /api/applications': applicationResult([applicationSummary()]), 'GET /api/applications/:id': application() })
    const { user } = renderApp('/applications?q=dta')
    await user.click(await screen.findByRole('link', { name: 'DTA' }))
    await screen.findByRole('heading', { level: 1, name: 'DTA' })

    await user.click(screen.getByRole('button', { name: 'Back' }))
    await waitFor(() => expect(currentLocation()).toBe('/applications?q=dta'))
  })

  it('says when there is nothing to show, and when loading fails', async () => {
    let answer: unknown = applicationResult([])
    fakeApi({ ...referenceRoutes, 'GET /api/applications': () => answer as ReturnType<typeof applicationResult> })
    const first = renderApp('/applications')
    expect(await screen.findByText(/no applications yet/i)).toBeInTheDocument()
    first.unmount()

    renderApp('/applications?q=zzz')
    expect(await screen.findByText('No applications match this search.')).toBeInTheDocument()
    answer = problem(500, 'Database is down')
    renderApp('/applications?q=other')
    expect(await screen.findByRole('alert')).toHaveTextContent('Database is down')
  })
})
