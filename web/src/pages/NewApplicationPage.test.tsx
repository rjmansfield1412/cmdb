import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { fakeApi, problem } from '../test/fakeApi'
import { currentLocation, renderApp } from '../test/renderApp'
import { application, referenceRoutes, tenantTeam, zoneEast } from '../test/sampleData'

describe('New application', () => {
  it('creates an application and opens its page', async () => {
    const api = fakeApi({ ...referenceRoutes, 'POST /api/applications': application(), 'GET /api/applications/:id': application() })
    const { user } = renderApp('/applications/new')

    await user.type(await screen.findByLabelText(/^name/i), ' DTA ')
    await screen.findByRole('option', { name: 'US-East' })
    await user.selectOptions(screen.getByLabelText(/zone/i), 'US-East')
    await user.type(screen.getByLabelText(/owner/i), 'tenant TEAM')
    await user.click(screen.getByRole('button', { name: 'Create application' }))

    await waitFor(() => expect(currentLocation()).toBe(`/applications/${application().id}`))
    expect(api.callsTo('POST /api/applications')[0].body).toEqual({ name: 'DTA', zoneId: zoneEast.id, ownerId: tenantTeam.id, description: null })
  })

  it('asks for a name and a zone before sending', async () => {
    const api = fakeApi(referenceRoutes)
    const { user } = renderApp('/applications/new')
    await user.click(await screen.findByRole('button', { name: 'Create application' }))

    expect(screen.getByText('Enter a name.')).toBeInTheDocument()
    expect(screen.getByText('Choose a zone.')).toBeInTheDocument()
    expect(api.callsTo('POST /api/applications')).toHaveLength(0)
  })

  it('shows why it was refused and keeps what was typed, also after visiting the zones page', async () => {
    fakeApi({ ...referenceRoutes, 'POST /api/applications': problem(409, "An application named 'DTA' already exists in this availability zone.") })
    const { user } = renderApp('/applications/new')
    await user.type(await screen.findByLabelText(/^name/i), 'dta')
    await screen.findByRole('option', { name: 'US-East' })
    await user.selectOptions(screen.getByLabelText(/zone/i), 'US-East')
    await user.click(screen.getByRole('button', { name: 'Create application' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('already exists in this availability zone')
    expect(screen.getByLabelText(/^name/i)).toHaveValue('dta')

    await user.click(screen.getByRole('link', { name: 'Add a zone' }))
    await user.click(await screen.findByRole('link', { name: 'go back to the new application' }))
    expect(await screen.findByLabelText(/^name/i)).toHaveValue('dta')
  })
})
