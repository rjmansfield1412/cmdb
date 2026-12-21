import { request } from './client'
import type { OsEntry, OsEntryInput } from './types'

const base = '/api/catalog/operating-systems'

export const listOperatingSystems = (signal?: AbortSignal) => request<OsEntry[]>('GET', base, undefined, signal)
export const createOperatingSystem = (input: OsEntryInput) => request<OsEntry>('POST', base, input)
export const updateOperatingSystem = (id: string, input: OsEntryInput) => request<OsEntry>('PUT', `${base}/${id}`, input)
export const deleteOperatingSystem = (id: string) => request<void>('DELETE', `${base}/${id}`)
