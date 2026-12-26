import { request, toQueryString } from './client'
import type {
  AuditPage,
  DeploymentEnvironment,
  ProductType,
  RegisterVmInput,
  VirtualMachine,
  VmImpact,
  VmSearchResult,
  VmSortField,
} from './types'

const base = '/api/virtual-machines'

export type VmSearch = {
  q?: string
  zone?: string
  owner?: string
  environment?: DeploymentEnvironment
  os?: string
  product?: string
  productType?: ProductType
  versionsOf?: readonly string[]
  sort?: VmSortField
  descending?: boolean
  page?: number
  pageSize?: number
}

export const searchVirtualMachines = (search: VmSearch, signal?: AbortSignal) =>
  request<VmSearchResult>(
    'GET',
    `${base}${toQueryString({ ...search, descending: search.descending ? true : undefined })}`,
    undefined,
    signal,
  )

export const getVirtualMachine = (id: string, signal?: AbortSignal) =>
  request<VirtualMachine>('GET', `${base}/${id}`, undefined, signal)

export const getVirtualMachineHistory = (id: string, page: number, signal?: AbortSignal) =>
  request<AuditPage>('GET', `${base}/${id}/history${toQueryString({ page })}`, undefined, signal)

/** The applications on the VM and those affected through them. Read it before a delete or an environment change. */
export const getVirtualMachineImpact = (id: string, signal?: AbortSignal) =>
  request<VmImpact>('GET', `${base}/${id}/impact`, undefined, signal)

export const registerVirtualMachine = (input: RegisterVmInput) => request<VirtualMachine>('POST', base, input)
export const deleteVirtualMachine = (id: string) => request<void>('DELETE', `${base}/${id}`)

export const renameVirtualMachine = (id: string, name: string) =>
  request<VirtualMachine>('PUT', `${base}/${id}/name`, { name })
export const changeEnvironment = (id: string, environment: DeploymentEnvironment) =>
  request<VirtualMachine>('PUT', `${base}/${id}/environment`, { environment })
export const changeOperatingSystem = (id: string, operatingSystemId: string, build: string | null) =>
  request<VirtualMachine>('PUT', `${base}/${id}/operating-system`, { operatingSystemId, build })
export const updateVmDetails = (id: string, ownerId: string | null, description: string | null) =>
  request<VirtualMachine>('PUT', `${base}/${id}/details`, { ownerId, description })
