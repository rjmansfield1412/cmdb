import { hashKey, queryOptions, useQuery, type QueryClient, type QueryKey } from '@tanstack/react-query'
import { getApplication, getApplicationImpact } from '../api/applications'
import { getOperatingSystemUsage, listOperatingSystems } from '../api/operatingSystems'
import { getProductUsage, listProducts } from '../api/products'
import { listTeams } from '../api/teams'
import type { ProductType } from '../api/types'
import { listUsers } from '../api/users'
import { getVirtualMachine, getVirtualMachineImpact } from '../api/virtualMachines'
import { listZones } from '../api/zones'

// Shared queries, so every page and picker reads the same cache.

export const zonesKey = ['zones'] as const
export const operatingSystemsKey = ['operating-systems'] as const
export const productsKey = ['products'] as const
export const teamsKey = ['teams'] as const
/** Everything that reads VMs: search results, VM pages, impact, counts and history. */
export const vmsKey = ['vms'] as const
/** Everything that reads applications: search results, application pages, impact, counts and history. */
export const applicationsKey = ['applications'] as const
export const auditKey = ['audit'] as const

export const useZones = () => useQuery({ queryKey: zonesKey, queryFn: ({ signal }) => listZones(signal) })

export const useOperatingSystems = () =>
  useQuery({ queryKey: operatingSystemsKey, queryFn: ({ signal }) => listOperatingSystems(signal) })

export const useProducts = (type?: ProductType) =>
  useQuery({ queryKey: [...productsKey, type ?? 'all'], queryFn: ({ signal }) => listProducts(type, signal) })

// Read again by each page: a form trusts only teams that are in the list.
export const useTeams = () => useQuery({ queryKey: teamsKey, queryFn: ({ signal }) => listTeams(signal), staleTime: 0 })

// What uses a catalogue entry, read while it is being edited. Without an id (a new entry) nothing is asked.
// Read again each time, however recent the last answer: a count of nothing would skip the question.
export const useOperatingSystemUsage = (id: string | undefined) =>
  useQuery({ queryKey: [...vmsKey, 'usage', id], queryFn: ({ signal }) => getOperatingSystemUsage(id!, signal), enabled: id !== undefined, staleTime: 0 })

export const useProductUsage = (id: string | undefined) =>
  useQuery({ queryKey: [...vmsKey, 'usage', id], queryFn: ({ signal }) => getProductUsage(id!, signal), enabled: id !== undefined, staleTime: 0 })

export const useUsers = () => useQuery({ queryKey: ['users'], queryFn: ({ signal }) => listUsers(signal) })

export const vmQuery = (id: string) => queryOptions({ queryKey: [...vmsKey, 'vm', id], queryFn: ({ signal }) => getVirtualMachine(id, signal) })

export const vmImpactQuery = (id: string) =>
  queryOptions({ queryKey: [...vmsKey, 'impact', id], queryFn: ({ signal }) => getVirtualMachineImpact(id, signal) })

export const applicationQuery = (id: string) =>
  queryOptions({ queryKey: [...applicationsKey, 'application', id], queryFn: ({ signal }) => getApplication(id, signal) })

export const applicationImpactQuery = (id: string) =>
  queryOptions({ queryKey: [...applicationsKey, 'impact', id], queryFn: ({ signal }) => getApplicationImpact(id, signal) })

/**
 * Refetches everything about VMs and applications. They show each other's names, and a change to one can mark the
 * other as needing review. `except` is the query that already holds the saved answer.
 */
export const refreshInventory = (client: QueryClient, except?: QueryKey) => {
  const skip = except && hashKey(except)
  return Promise.all(
    [vmsKey, applicationsKey].map((queryKey) => client.invalidateQueries({ queryKey, predicate: (q) => q.queryHash !== skip })),
  )
}
