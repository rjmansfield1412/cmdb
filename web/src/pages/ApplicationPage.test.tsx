import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Application, CopiedApplication } from '../api/types'
import { fakeApi, problem, type FakeAnswer } from '../test/fakeApi'
import { currentLocation, dialogGone, go, hiddenBehindDialog, renderApp } from '../test/renderApp'
import { application, applicationResult, referenceRoutes, zoneWest } from '../test/sampleData'

const dta = application()
const page = `/applications/${dta.id}`
const affected = [
  { id: 'app-billing', name: 'Billing', through: [] },
  { id: 'app-reports', name: 'Reports', through: [{ id: 'app-portal', name: 'Customer Portal' }, { id: 'app-billing', name: 'Billing' }] },
]

const routes = (extra: Record<string, FakeAnswer> = {}, app: Application = dta): Record<string, FakeAnswer> => ({
  ...referenceRoutes,
  'GET /api/applications': applicationResult([]),
  'GET /api/applications/:id': app,
  'GET /api/applications/:id/impact': { affected },
  'GET /api/applications/:id/history': {
    items: [{ id: 'h1', at: '2026-12-21T10:00:00Z', userId: 'u', userDisplayName: 'rob', action: 'Created', itemType: 'Application', itemId: dta.id, itemName: 'DTA', virtualMachineId: null, summary: 'Created' }],
    totalCount: 1, page: 1, pageSize: 50,
  },
  ...extra,
})

const section = (name: string) => screen.getByRole('region', { name })
const opened = () => screen.findByRole('heading', { level: 1, name: 'DTA' })

describe('Application page', () => {
  it('shows its sections, with a zone that cannot be edited', async () => {
    fakeApi(routes())
    renderApp(page)
    await opened()

    expect(section('Zone')).toHaveTextContent('US-East')
    expect(within(section('Zone')).queryByRole('button')).not.toBeInTheDocument()
    expect(within(section('Used by')).getByRole('link', { name: 'Billing' })).toHaveAttribute('href', '/applications/app-billing')
    expect(await within(section('History')).findByRole('cell', { name: 'Created' })).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Needs review' })).not.toBeInTheDocument()
  })

  it('saves the name, and the owner and description, separately', async () => {
    let current = dta
    const api = fakeApi(routes({
      'GET /api/applications/:id': () => current,
      'PUT /api/applications/:id/name': (r) => (current = { ...current, ...(r.body as object) }),
      'PUT /api/applications/:id/details': () => (current = { ...current, owner: null }),
    }))
    const { user } = renderApp(page)
    await opened()

    await user.click(within(section('Name')).getByRole('button', { name: 'Edit name' }))
    await user.type(within(section('Name')).getByLabelText(/name/i), ' 2')
    await user.click(within(section('Name')).getByRole('button', { name: 'Save' }))
    await screen.findByRole('heading', { level: 1, name: 'DTA 2' })
    await user.click(within(section('Owner and description')).getByRole('button', { name: 'Edit owner and description' }))
    await user.clear(within(section('Owner and description')).getByLabelText(/owner/i))
    await user.click(within(section('Owner and description')).getByRole('button', { name: 'Save' }))
    await within(section('Owner and description')).findByText('No owner')

    expect(api.callsTo('PUT /api/applications/:id/name')[0].body).toEqual({ name: 'DTA 2' })
    expect(api.callsTo('PUT /api/applications/:id/details')[0].body).toEqual({ ownerId: null, description: 'Tenant app' })
  })

  it('lists every review reason and clears exactly those shown', async () => {
    const reasons = [
      { id: 'r1', at: '2026-12-21T10:00:00Z', by: 'Rob', what: 'vm-db01 was deleted. Database has no VMs left in Production.' },
      { id: 'r2', at: '2026-12-21T11:00:00Z', by: 'Ann', what: 'Search platform was deleted.' },
    ]
    let current = application({ needsReview: true, reviewReasons: reasons })
    const api = fakeApi(routes({
      'GET /api/applications/:id': () => current,
      'POST /api/applications/:id/review': () => (current = dta),
    }))
    const { user } = renderApp(page)
    await opened()

    const banner = section('Needs review')
    expect(within(banner).getAllByRole('listitem').map((i) => i.textContent)).toEqual([
      expect.stringMatching(/vm-db01 was deleted. Database has no VMs left in Production\..*Rob/),
      expect.stringMatching(/Search platform was deleted\..*Ann/),
    ])
    await user.click(within(banner).getByRole('button', { name: 'Mark as reviewed' }))
    await waitFor(() => expect(screen.queryByRole('region', { name: 'Needs review' })).not.toBeInTheDocument())
    expect(api.callsTo('POST /api/applications/:id/review')[0].body).toEqual({ reasonIds: ['r1', 'r2'] })
  })

  it('shows a review that was refused', async () => {
    const reasons = [{ id: 'r1', at: '2026-12-21T10:00:00Z', by: 'Rob', what: 'vm-db01 was deleted.' }]
    fakeApi(routes({ 'POST /api/applications/:id/review': problem(409, 'Someone else changed it.') }, application({ needsReview: true, reviewReasons: reasons })))
    const { user } = renderApp(page)
    await opened()
    await user.click(screen.getByRole('button', { name: 'Mark as reviewed' }))
    expect(await within(section('Needs review')).findByRole('alert')).toHaveTextContent('Someone else changed it.')
  })

  it('lists what is affected if it fails, with the route', async () => {
    fakeApi(routes())
    renderApp(page)
    await opened()

    const list = await within(section('If this fails')).findByRole('list')
    expect(within(list).getAllByRole('listitem').map((i) => i.textContent)).toEqual(['Billing, directly', 'Reports, through Customer Portal and Billing'])
    expect(within(list).getByRole('link', { name: 'Reports' })).toHaveAttribute('href', '/applications/app-reports')
  })

  it('warns what depends on it and needs its name typed before deleting', async () => {
    const api = fakeApi(routes({ 'DELETE /api/applications/:id': undefined }))
    const { user } = renderApp(page)
    await opened()

    await user.click(screen.getByRole('button', { name: 'Delete application' }))
    const dialog = await screen.findByRole('alertdialog', { name: 'Delete DTA?' })
    expect(await within(dialog).findByText('Reports, through Customer Portal and Billing')).toBeInTheDocument()
    expect(within(dialog).getByText(/will be marked as needing review/)).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Delete' })).toBeDisabled()
    await user.type(within(dialog).getByLabelText('Type DTA to confirm'), 'dta')
    await user.click(within(dialog).getByRole('button', { name: 'Delete' }))

    await waitFor(() => expect(currentLocation()).toBe('/applications'))
    expect(api.callsTo('DELETE /api/applications/:id')).toHaveLength(1)
  })

  it('says when the affected applications cannot be loaded, and still allows the delete', async () => {
    let fail = true
    fakeApi(routes({ 'GET /api/applications/:id/impact': () => (fail ? problem(500, 'Database is down') : { affected }) }))
    const { user } = renderApp(page)
    await opened()

    await user.click(screen.getByRole('button', { name: 'Delete application' }))
    const dialog = await screen.findByRole('alertdialog')
    expect(await within(dialog).findByRole('alert')).toHaveTextContent(/affected applications could not be loaded/i)
    await user.type(within(dialog).getByLabelText('Type DTA to confirm'), 'DTA')
    expect(within(dialog).getByRole('button', { name: 'Delete' })).toBeEnabled()

    fail = false
    await user.click(within(dialog).getByRole('button', { name: 'Try again' }))
    expect(await within(dialog).findByText('Billing, directly')).toBeInTheDocument()
  })

  it('copies to another zone, opens the copy and lists what was left out', async () => {
    const west = application({ id: 'dta-west', zone: { id: zoneWest.id, name: zoneWest.name }, dependsOn: [] })
    const copied: CopiedApplication = {
      application: west,
      dependenciesLeftOut: ['Search platform'],
      urlsLeftOut: [
        { component: 'Front end', url: 'https://dta.useast.example.com', reason: 'External' },
        { component: 'Front end', url: 'https://dta-test.internal/app', reason: 'AlreadyUsed' },
      ],
    }
    const api = fakeApi(routes({
      'GET /api/applications/:id': (r) => (r.params.id === west.id ? west : dta),
      'POST /api/applications/:id/copies': copied,
    }))
    const { user } = renderApp(page)
    await opened()

    await user.click(screen.getByRole('button', { name: 'Copy to another zone' }))
    const dialog = await screen.findByRole('dialog', { name: 'Copy DTA to another zone' })
    await screen.findByRole('option', { name: 'US-West' })
    expect(within(dialog).getAllByRole('option').map((o) => o.textContent)).toEqual(['Choose a zone', 'US-West'])
    await user.selectOptions(within(dialog).getByLabelText(/zone/i), 'US-West')
    await user.click(within(dialog).getByRole('button', { name: 'Copy' }))

    await waitFor(() => expect(currentLocation()).toBe('/applications/dta-west'))
    const note = await screen.findByRole('region', { name: 'Left out of the copy' })
    expect(within(note).getAllByRole('listitem').map((i) => i.textContent)).toEqual([
      'Dependency on Search platform: US-West has no application with that name.',
      'https://dta.useast.example.com (Front end): External URLs belong to one zone. Add the one for US-West.',
      'https://dta-test.internal/app (Front end): already used in US-West.',
    ])
    expect(api.callsTo('POST /api/applications/:id/copies')[0].body).toEqual({ zoneId: zoneWest.id })
    await user.click(within(note).getByRole('button', { name: 'Dismiss' }))
    expect(screen.queryByRole('region', { name: 'Left out of the copy' })).not.toBeInTheDocument()
  })

  it('shows why a copy was refused', async () => {
    fakeApi(routes({ 'POST /api/applications/:id/copies': problem(409, "An application named 'DTA' already exists in this availability zone.") }))
    const { user } = renderApp(page)
    await opened()
    await user.click(screen.getByRole('button', { name: 'Copy to another zone' }))
    const dialog = await screen.findByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Copy' }))
    expect(within(dialog).getByText('Choose a zone.')).toBeInTheDocument()
    await user.selectOptions(within(dialog).getByLabelText(/zone/i), await screen.findByRole('option', { name: 'US-West' }))
    await user.click(within(dialog).getByRole('button', { name: 'Copy' }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('already exists')
  })

  it('says who deleted an application and when, and still shows its history', async () => {
    const entry = { userId: 'u', userDisplayName: 'Ann', itemType: 'Application', itemId: dta.id, itemName: 'DTA', virtualMachineId: null }
    fakeApi(routes({
      'GET /api/applications/:id': problem(404, 'Not found'),
      'GET /api/applications/:id/history': {
        items: [
          { ...entry, id: 'h2', at: '2026-12-22T10:00:00Z', action: 'Deleted', summary: 'Deleted' },
          { ...entry, id: 'h1', at: '2026-12-21T10:00:00Z', action: 'Created', summary: 'Created' },
        ],
        totalCount: 2, page: 1, pageSize: 50,
      },
    }))
    renderApp(page)
    await opened()
    expect(screen.getByText('This application was deleted')).toBeInTheDocument()
    expect(screen.getByText(/^Ann deleted it on /)).toBeInTheDocument()
    expect(await screen.findByRole('cell', { name: 'Created' })).toBeInTheDocument()
  })

  it('says when there never was an application at the address', async () => {
    fakeApi(routes({ 'GET /api/applications/:id': problem(404, 'Not found'), 'GET /api/applications/:id/history': problem(404, 'Not found') }))
    renderApp(page)
    expect(await screen.findByText('No application found at this address')).toBeInTheDocument()
  })
})

describe('Leaving through the browser history with a dialog open', () => {
  const other = application({ id: 'app-other', name: 'Billing' })
  const either: FakeAnswer = (r) => (r.params.id === other.id ? other : dta)

  it('closes the dialog and leaves the other application readable', async () => {
    fakeApi(routes({ 'GET /api/applications/:id': either }))
    const { user } = renderApp([page, `/applications/${other.id}`])
    await screen.findByRole('heading', { level: 1, name: 'Billing' })
    go(-1)
    await opened()
    await user.click(screen.getByRole('button', { name: 'Delete application' }))
    await hiddenBehindDialog()

    go(1)

    await dialogGone()
    expect(await screen.findByRole('heading', { level: 1, name: 'Billing' })).toBeInTheDocument()
  })

  it('leaves a different page readable too', async () => {
    fakeApi(routes())
    const { user } = renderApp(['/applications', page])
    await opened()
    await user.click(screen.getByRole('button', { name: 'Copy to another zone' }))
    await hiddenBehindDialog()

    go(-1)

    await dialogGone()
    expect(await screen.findByRole('heading', { level: 1, name: 'Applications' })).toBeInTheDocument()
  })
})
