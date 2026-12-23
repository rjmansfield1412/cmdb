import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Team } from '../api/types'
import { fakeApi, problem, type FakeAnswer } from '../test/fakeApi'
import { currentLocation, dialogGone, renderApp } from '../test/renderApp'
import { platformTeam, tenantTeam } from '../test/sampleData'

const names = () => within(screen.getByRole('table', { name: 'Teams' })).getAllByRole('row').slice(1).map((r) => within(r).getAllByRole('cell')[0].textContent)

/** A team list that changes as teams are added, edited and deleted. */
const teamRoutes = (extra: Record<string, FakeAnswer> = {}): Record<string, FakeAnswer> => {
  let teams: Team[] = [platformTeam]
  return {
    'GET /api/catalog/teams': () => teams,
    'POST /api/catalog/teams': (r) => {
      const team = { id: tenantTeam.id, ...(r.body as Omit<Team, 'id'>) }
      teams = [...teams, team]
      return team
    },
    'PUT /api/catalog/teams/:id': (r) => {
      const team = { id: r.params.id, ...(r.body as Omit<Team, 'id'>) }
      teams = teams.map((t) => (t.id === team.id ? team : t))
      return team
    },
    'DELETE /api/catalog/teams/:id': (r) => {
      teams = teams.filter((t) => t.id !== r.params.id)
      return undefined
    },
    ...extra,
  }
}

describe('Teams page', () => {
  it('is in the menu and lists teams with their descriptions', async () => {
    fakeApi(teamRoutes())
    const { user } = renderApp('/virtual-machines')
    await user.click(await screen.findByRole('link', { name: 'Teams' }))

    expect(await screen.findByRole('table', { name: 'Teams' })).toBeInTheDocument()
    expect(names()).toEqual(['Platform team'])
    expect(screen.getByRole('cell', { name: 'Shared services' })).toBeInTheDocument()
  })

  it('says so when there are none', async () => {
    fakeApi(teamRoutes({ 'GET /api/catalog/teams': [] }))
    renderApp('/teams')
    expect(await screen.findByText(/no teams yet/i)).toBeInTheDocument()
  })

  it('shows an error and tries again', async () => {
    let fail = true
    fakeApi(teamRoutes({ 'GET /api/catalog/teams': () => (fail ? problem(500, 'Database is down') : [platformTeam]) }))
    const { user } = renderApp('/teams')
    expect(await screen.findByRole('alert')).toHaveTextContent('Database is down')
    fail = false
    await user.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByRole('table', { name: 'Teams' })).toBeInTheDocument()
  })

  it('creates, renames and deletes a team', async () => {
    const api = fakeApi(teamRoutes())
    const { user } = renderApp('/teams')

    await user.click(await screen.findByRole('button', { name: 'New team' }))
    let dialog = await screen.findByRole('dialog', { name: 'New team' })
    await user.type(within(dialog).getByLabelText(/^name/i), ' Payments ')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(names()).toEqual(['Platform team', 'Payments']))
    expect(api.callsTo('POST /api/catalog/teams')[0].body).toEqual({ name: 'Payments', description: null })
    await dialogGone()

    await user.click(screen.getByRole('button', { name: 'Edit Payments' }))
    dialog = await screen.findByRole('dialog', { name: 'Edit team' })
    await user.type(within(dialog).getByLabelText(/^name/i), ' EU')
    await user.type(within(dialog).getByLabelText(/description/i), 'Cards')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(names()).toEqual(['Platform team', 'Payments EU']))
    expect(api.callsTo('PUT /api/catalog/teams/:id')[0].body).toEqual({ name: 'Payments EU', description: 'Cards' })
    await dialogGone()

    await user.click(screen.getByRole('button', { name: 'Delete Payments EU' }))
    await user.click(within(await screen.findByRole('alertdialog', { name: 'Delete Payments EU?' })).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(names()).toEqual(['Platform team']))
  })

  it('shows a taken name in the form and keeps what was typed', async () => {
    fakeApi(teamRoutes({ 'POST /api/catalog/teams': problem(409, "A team named 'Platform team' already exists.") }))
    const { user } = renderApp('/teams')
    await user.click(await screen.findByRole('button', { name: 'New team' }))
    const dialog = await screen.findByRole('dialog', { name: 'New team' })
    await user.type(within(dialog).getByLabelText(/^name/i), 'platform team')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('already exists')
    expect(within(dialog).getByLabelText(/^name/i)).toHaveValue('platform team')
  })

  it('says what a team that cannot be deleted still owns, with links', async () => {
    const count = (total: number): FakeAnswer => (r) => ({ items: [], totalCount: r.query.get('owner') === platformTeam.id ? total : 0, page: 1, pageSize: 1, corrections: [] })
    fakeApi(teamRoutes({
      'DELETE /api/catalog/teams/:id': problem(409, 'This team still owns 2 virtual machines and 1 application.'),
      'GET /api/virtual-machines': count(2),
      'GET /api/applications': count(1),
    }))
    const { user } = renderApp('/teams')
    await user.click(await screen.findByRole('button', { name: 'Delete Platform team' }))
    const dialog = await screen.findByRole('alertdialog')
    await user.click(within(dialog).getByRole('button', { name: 'Delete' }))

    expect(await within(dialog).findByText(/it owns 2 virtual machines and 1 application/)).toBeInTheDocument()
    await user.click(within(dialog).getByRole('link', { name: 'Show the applications' }))
    await waitFor(() => expect(currentLocation()).toBe(`/applications?owner=${platformTeam.id}`))
  })
})
