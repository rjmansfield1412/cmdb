import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { fakeApi, problem, type FakeAnswer } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'
import { application, applicationResult, applicationSummary, referenceRoutes, zoneEast } from '../test/sampleData'

const dta = application()
const page = `/applications/${dta.id}`
const routes = (extra: Record<string, FakeAnswer> = {}): Record<string, FakeAnswer> => ({
  ...referenceRoutes,
  'GET /api/applications': applicationResult([
    applicationSummary(),
    applicationSummary({ id: 'app-elastic', name: 'Search platform' }),
    applicationSummary({ id: 'app-portal', name: 'Customer Portal' }),
  ]),
  'GET /api/applications/:id': dta,
  'GET /api/applications/:id/impact': { affected: [] },
  'GET /api/applications/:id/history': { items: [], totalCount: 0, page: 1, pageSize: 50 },
  ...extra,
})

describe('Dependencies', () => {
  it('offers other applications in the zone that it does not depend on yet', async () => {
    const api = fakeApi(routes({ 'POST /api/applications/:id/dependencies': { ...dta, dependsOn: [...dta.dependsOn, { id: 'app-portal', name: 'Customer Portal' }] } }))
    const { user } = renderApp(page)
    const section = await screen.findByRole('region', { name: 'Depends on' })

    await user.click(within(section).getByRole('button', { name: 'Add dependency' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add dependency' })
    await user.type(within(dialog).getByRole('combobox', { name: 'Application' }), 'port')
    await waitFor(() => expect(screen.getAllByRole('option').map((o) => o.textContent)).toEqual(['Customer Portal']))
    await user.keyboard('{Enter}')
    expect(within(dialog).getByRole('combobox', { name: 'Application' })).toHaveValue('Customer Portal')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await within(section).findByRole('link', { name: 'Customer Portal' })).toBeInTheDocument()
    expect(api.callsTo('POST /api/applications/:id/dependencies')[0].body).toEqual({ applicationId: 'app-portal' })
    expect(api.callsTo('GET /api/applications').every((c) => c.query.get('zone') === zoneEast.id)).toBe(true)
  })

  it('keeps the arrow keys in charge when the pointer only rests on the list', async () => {
    fakeApi(routes({ 'GET /api/applications': applicationResult(['A', 'B', 'C'].map((n) => applicationSummary({ id: n, name: `Portal ${n}` }))) }))
    const { user } = renderApp(page)
    await user.click(await screen.findByRole('button', { name: 'Add dependency' }))
    await user.type(within(await screen.findByRole('dialog')).getByRole('combobox', { name: 'Application' }), 'port')
    const first = await screen.findByRole('option', { name: 'Portal A' })
    await user.keyboard('{ArrowDown}{ArrowDown}')
    // What a browser fires when the list scrolls under a pointer that hasn't moved.
    fireEvent.mouseOver(first)
    expect(screen.getByRole('option', { name: 'Portal C' })).toHaveAttribute('aria-selected', 'true')
  })

  it('removes a dependency after asking', async () => {
    const api = fakeApi(routes({ 'DELETE /api/applications/:id/dependencies/:other': { ...dta, dependsOn: [] } }))
    const { user } = renderApp(page)
    await user.click(await screen.findByRole('button', { name: 'Remove Search platform' }))
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Remove' }))
    expect(await screen.findByText('It depends on no other application.')).toBeInTheDocument()
    expect(api.callsTo('DELETE /api/applications/:id/dependencies/:other')[0].params.other).toBe('app-elastic')
  })

  it('says when the picker cannot load, and offers to try again', async () => {
    let fail = true
    fakeApi(routes({ 'GET /api/applications': () => (fail ? problem(500, 'Database is down') : applicationResult([applicationSummary({ id: 'x', name: 'Customer Portal' })])) }))
    const { user } = renderApp(page)
    await user.click(await screen.findByRole('button', { name: 'Add dependency' }))
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByRole('combobox', { name: 'Application' }), 'port')
    expect(await within(dialog).findByText(/could not be loaded/)).toBeInTheDocument()
    fail = false
    await user.click(within(dialog).getByRole('button', { name: 'Try again' }))
    await user.click(within(dialog).getByRole('combobox', { name: 'Application' }))
    expect(await screen.findByRole('option', { name: 'Customer Portal' })).toBeInTheDocument()
  })

  it('says when there are more matches than it shows', async () => {
    fakeApi(routes({ 'GET /api/applications': { ...applicationResult([applicationSummary({ id: 'x', name: 'Customer Portal' })]), totalCount: 57 } }))
    const { user } = renderApp(page)
    await user.click(await screen.findByRole('button', { name: 'Add dependency' }))
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByRole('combobox', { name: 'Application' }), 'port')
    expect(await within(dialog).findByText('Showing the first 1. Keep typing to narrow the list.')).toBeInTheDocument()
  })

  it('says when no application matches', async () => {
    fakeApi(routes({ 'GET /api/applications': applicationResult([]) }))
    const { user } = renderApp(page)
    await user.click(await screen.findByRole('button', { name: 'Add dependency' }))
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByRole('combobox', { name: 'Application' }), 'zzz')
    expect(await within(dialog).findByText('Nothing in this zone matches.')).toBeInTheDocument()
  })
})
