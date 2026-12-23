import { request, toQueryString } from './client'
import type {
  Application,
  ApplicationImpact,
  ApplicationInput,
  ApplicationSearchResult,
  ApplicationSortField,
  AuditPage,
  ComponentInput,
  CopiedApplication,
  DeploymentEnvironment,
  EndpointInput,
} from './types'

const base = '/api/applications'

export type ApplicationSearch = {
  q?: string
  zone?: string
  owner?: string
  environment?: DeploymentEnvironment
  needsReview?: boolean
  sort?: ApplicationSortField
  descending?: boolean
  page?: number
  pageSize?: number
}

export const searchApplications = (search: ApplicationSearch, signal?: AbortSignal) =>
  request<ApplicationSearchResult>(
    'GET',
    `${base}${toQueryString({ ...search, descending: search.descending ? true : undefined })}`,
    undefined,
    signal,
  )

export const getApplication = (id: string, signal?: AbortSignal) => request<Application>('GET', `${base}/${id}`, undefined, signal)

export const getApplicationHistory = (id: string, page: number, signal?: AbortSignal) =>
  request<AuditPage>('GET', `${base}/${id}/history${toQueryString({ page })}`, undefined, signal)

/** Every application affected if this one fails. */
export const getApplicationImpact = (id: string, signal?: AbortSignal) =>
  request<ApplicationImpact>('GET', `${base}/${id}/impact`, undefined, signal)

export const createApplication = (input: ApplicationInput) => request<Application>('POST', base, input)
export const deleteApplication = (id: string) => request<void>('DELETE', `${base}/${id}`)
export const renameApplication = (id: string, name: string) => request<Application>('PUT', `${base}/${id}/name`, { name })
export const updateApplicationDetails = (id: string, ownerId: string | null, description: string | null) =>
  request<Application>('PUT', `${base}/${id}/details`, { ownerId, description })

/** Clears only the given reasons, so one that arrived since the page loaded is kept. */
export const markReviewed = (id: string, reasonIds: string[]) => request<Application>('POST', `${base}/${id}/review`, { reasonIds })

export const copyApplication = (id: string, zoneId: string) => request<CopiedApplication>('POST', `${base}/${id}/copies`, { zoneId })

export const addDependency = (id: string, applicationId: string) =>
  request<Application>('POST', `${base}/${id}/dependencies`, { applicationId })
export const removeDependency = (id: string, applicationId: string) =>
  request<Application>('DELETE', `${base}/${id}/dependencies/${applicationId}`)

const component = (id: string, componentId: string) => `${base}/${id}/components/${componentId}`

export const addComponent = (id: string, input: ComponentInput) => request<Application>('POST', `${base}/${id}/components`, input)
export const updateComponent = (id: string, componentId: string, input: ComponentInput) =>
  request<Application>('PUT', component(id, componentId), input)
export const removeComponent = (id: string, componentId: string) => request<Application>('DELETE', component(id, componentId))

export const placeComponent = (id: string, componentId: string, virtualMachineId: string, installedSoftwareId: string | null) =>
  request<Application>('POST', `${component(id, componentId)}/placements`, { virtualMachineId, installedSoftwareId })
export const linkPlacement = (id: string, componentId: string, placementId: string, installedSoftwareId: string | null) =>
  request<Application>('PUT', `${component(id, componentId)}/placements/${placementId}`, { installedSoftwareId })
export const removePlacement = (id: string, componentId: string, placementId: string) =>
  request<Application>('DELETE', `${component(id, componentId)}/placements/${placementId}`)

export const addEndpoint = (id: string, componentId: string, input: EndpointInput) =>
  request<Application>('POST', `${component(id, componentId)}/endpoints`, input)
export const updateEndpoint = (id: string, componentId: string, endpointId: string, input: EndpointInput) =>
  request<Application>('PUT', `${component(id, componentId)}/endpoints/${endpointId}`, input)
export const removeEndpoint = (id: string, componentId: string, endpointId: string) =>
  request<Application>('DELETE', `${component(id, componentId)}/endpoints/${endpointId}`)
