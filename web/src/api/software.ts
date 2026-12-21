import { request } from './client'
import type { VirtualMachine } from './types'

const base = (vmId: string) => `/api/virtual-machines/${vmId}/software`

export const installSoftware = (vmId: string, productId: string, version: string, installPath: string | null) =>
  request<VirtualMachine>('POST', base(vmId), { productId, version, installPath })
export const updateSoftware = (vmId: string, softwareId: string, version: string, installPath: string | null) =>
  request<VirtualMachine>('PUT', `${base(vmId)}/${softwareId}`, { version, installPath })
export const uninstallSoftware = (vmId: string, softwareId: string) =>
  request<VirtualMachine>('DELETE', `${base(vmId)}/${softwareId}`)
