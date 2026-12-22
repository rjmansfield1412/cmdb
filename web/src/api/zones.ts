import { request } from './client'
import type { Zone, ZoneInput } from './types'

const base = '/api/zones'

export const listZones = (signal?: AbortSignal) => request<Zone[]>('GET', base, undefined, signal)
export const createZone = (input: ZoneInput) => request<Zone>('POST', base, input)
export const updateZone = (id: string, input: ZoneInput) => request<Zone>('PUT', `${base}/${id}`, input)
export const deleteZone = (id: string) => request<void>('DELETE', `${base}/${id}`)
/** Sets the zone's external domain, or clears it with null. */
export const setExternalDomain = (id: string, externalDomain: string | null) =>
  request<Zone>('PUT', `${base}/${id}/external-domain`, { externalDomain })
