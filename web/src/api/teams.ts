import { request } from './client'
import type { Team, TeamInput } from './types'

const base = '/api/catalog/teams'

export const listTeams = (signal?: AbortSignal) => request<Team[]>('GET', base, undefined, signal)
export const createTeam = (input: TeamInput) => request<Team>('POST', base, input)
export const updateTeam = (id: string, input: TeamInput) => request<Team>('PUT', `${base}/${id}`, input)
export const deleteTeam = (id: string) => request<void>('DELETE', `${base}/${id}`)
