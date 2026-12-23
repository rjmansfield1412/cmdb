import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Team } from '../api/types'
import { fakeApi, problem, type FakeAnswer } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'
import { application, platformTeam, referenceRoutes, tenantTeam } from '../test/sampleData'

const payments: Team = { id: 'd3d3d3d3-d3d3-d3d3-d3d3-d3d3d3d3d3d3', name: 'Payments', description: null }
const page = `/applications/${application().id}`

/** An application page whose owner is being edited, with a team list that grows as teams are added. */
async function editOwner(extra: (add: (team: Team) => void) => Record<string, FakeAnswer> = () => ({})) {
  let teams = [platformTeam, tenantTeam]
  const add = (team: Team) => void (teams = [...teams, team])
  const api = fakeApi({
    ...referenceRoutes,
    'GET /api/applications/:id': application({ owner: null }),
    'GET /api/applications/:id/impact': { affected: [] },
    'GET /api/applications/:id/history': { items: [], totalCount: 0, page: 1, pageSize: 50 },
    'PUT /api/applications/:id/details': application(),
    'GET /api/catalog/teams': () => teams,
    'POST /api/catalog/teams': () => {
      add(payments)
      return payments
    },
    ...extra(add),
  })
  const { user } = renderApp(page)
  await user.click(await screen.findByRole('button', { name: 'Edit owner and description' }))
  const section = within(screen.getByRole('region', { name: 'Owner and description' }))
  const owner = section.getByRole('combobox', { name: 'Owner' })
  return {
    api, user, section, owner,
    options: () => screen.queryAllByRole('option').map((o) => o.textContent),
    save: () => user.click(section.getByRole('button', { name: 'Save' })),
    saved: () => api.callsTo('PUT /api/applications/:id/details').map((c) => (c.body as { ownerId: string | null }).ownerId),
    created: () => api.callsTo('POST /api/catalog/teams').map((c) => c.body),
  }
}

describe('Owner picker', () => {
  it('shows close matches first, then offers to add the team', async () => {
    const { user, owner, options } = await editOwner()
    await user.type(owner, 'Platfrom')
    await waitFor(() => expect(options()).toEqual(['Platform team', 'Add team “Platfrom”']))
  })

  it('adds a missing team with the keyboard, and selects it', async () => {
    const { user, owner, save, saved, created, section } = await editOwner()
    await user.type(owner, ' Payments ')
    await screen.findByRole('option', { name: 'Add team “Payments”' })
    await user.keyboard('{Enter}')
    expect(await section.findByText('Added to the team list and chosen.')).toBeInTheDocument()
    expect(owner).toHaveValue('Payments')

    await save()
    await waitFor(() => expect(saved()).toEqual([payments.id]))
    expect(created()).toEqual([{ name: 'Payments', description: null }])
  })

  it('selects an existing name typed in any case, and does not offer to add it', async () => {
    const { user, owner, options, save, saved } = await editOwner()
    await user.type(owner, 'TENANT team')
    await waitFor(() => expect(options()).toEqual(['Tenant team']))
    await save()
    await waitFor(() => expect(saved()).toEqual([tenantTeam.id]))
  })

  it('does not save a name that is not a team', async () => {
    const { user, owner, section, save, saved } = await editOwner()
    await user.type(owner, 'Nobody')
    await save()
    expect(await section.findByText('Choose a team from the list, or add this one.')).toBeInTheDocument()
    expect(saved()).toEqual([])

    await user.clear(owner)
    await save()
    await waitFor(() => expect(saved()).toEqual([null]))
  })

  it('uses the team someone else has just added, and says so', async () => {
    const { user, owner, section, save, saved } = await editOwner((add) => ({
      'POST /api/catalog/teams': () => {
        add({ ...payments, name: 'payments' })
        return problem(409, "A team named 'payments' already exists.")
      },
    }))
    await user.type(owner, 'Payments')
    await user.click(await screen.findByRole('option', { name: 'Add team “Payments”' }))
    expect(await section.findByText('Someone else has just added this team, so theirs is chosen.')).toBeInTheDocument()
    await save()
    await waitFor(() => expect(saved()).toEqual([payments.id]))
  })

  it('says why a team could not be added, and keeps what was typed', async () => {
    const { user, owner, section, saved, save } = await editOwner(() => ({ 'POST /api/catalog/teams': problem(500, 'Database is down') }))
    await user.type(owner, 'Payments')
    await user.click(await screen.findByRole('option', { name: 'Add team “Payments”' }))
    expect(await section.findByText('The team was not added. Database is down')).toBeInTheDocument()
    expect(owner).toHaveValue('Payments')
    await save()
    expect(saved()).toEqual([])
  })

  it('does not add the team twice when saving the form fails and is tried again', async () => {
    let fail = true
    const { user, owner, section, save, saved, created } = await editOwner(() => ({
      'PUT /api/applications/:id/details': () => (fail ? problem(409, 'Someone else changed it.') : application()),
    }))
    await user.type(owner, 'Payments')
    await user.click(await screen.findByRole('option', { name: 'Add team “Payments”' }))
    await section.findByText('Added to the team list and chosen.')
    await save()
    expect(await section.findByRole('alert')).toHaveTextContent('Someone else changed it.')
    fail = false
    await save()
    await waitFor(() => expect(saved()).toEqual([payments.id, payments.id]))
    expect(created()).toHaveLength(1)
  })

  it('keeps what is typed elsewhere in the form while the team is being added', async () => {
    const waiting: { answer?: (team: Team) => void } = {}
    const { user, owner, section, save, api } = await editOwner((add) => ({
      'POST /api/catalog/teams': () => new Promise<Team>((resolve) => (waiting.answer = (team) => {
        add(team)
        resolve(team)
      })),
    }))
    await user.type(owner, 'Payments')
    await user.click(await screen.findByRole('option', { name: 'Add team “Payments”' }))
    expect(await section.findByText('Adding the team…')).toBeInTheDocument()
    await user.type(section.getByLabelText('Description'), '!')
    waiting.answer?.(payments)
    await section.findByText('Added to the team list and chosen.')
    await save()
    await waitFor(() => expect(api.callsTo('PUT /api/applications/:id/details').map((c) => c.body)).toEqual([{ ownerId: payments.id, description: 'Tenant app!' }]))
  })

  it('offers a retry when teams cannot be loaded, and adds nothing until they are', async () => {
    let fail = true
    const { user, owner, section, options } = await editOwner(() => ({ 'GET /api/catalog/teams': () => (fail ? problem(500, 'Down') : [platformTeam]) }))
    expect(await section.findByText(/the team list could not be loaded/i)).toBeInTheDocument()
    await user.type(owner, 'Plat')
    expect(options()).toEqual([])
    fail = false
    await user.click(section.getByRole('button', { name: 'Try again' }))
    await user.click(owner)
    await waitFor(() => expect(options()).toEqual(['Platform team', 'Add team “Plat”']))
  })

  it('does not get stuck on a team that was deleted after it was chosen', async () => {
    let teams = [platformTeam]
    const { user, owner, section, save, saved, created } = await editOwner(() => ({
      'GET /api/catalog/teams': () => teams,
      'POST /api/catalog/teams': () => {
        teams = [{ ...platformTeam, id: payments.id }]
        return teams[0]
      },
      'PUT /api/applications/:id/details': (r) =>
        teams.some((t) => t.id === (r.body as { ownerId: string }).ownerId) ? application() : problem(400, 'That team is not in the team catalogue.'),
    }))
    await user.type(owner, 'Platform')
    await user.click(await screen.findByRole('option', { name: 'Platform team' }))
    teams = []
    await save()
    expect(await section.findByText('Choose a team from the list, or add this one.')).toBeInTheDocument()

    await user.click(owner)
    await user.click(await screen.findByRole('option', { name: 'Add team “Platform team”' }))
    await section.findByText('Added to the team list and chosen.')
    await save()
    await waitFor(() => expect(saved()).toEqual([platformTeam.id, payments.id]))
    expect(created()).toHaveLength(1)
  })
})
