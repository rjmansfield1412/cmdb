import { useQuery } from '@tanstack/react-query'
import { listOperatingSystems } from '../api/operatingSystems'
import { listProducts } from '../api/products'
import type { ProductType } from '../api/types'
import { listUsers } from '../api/users'
import { listZones } from '../api/zones'

// Shared queries for reference data, so every page and picker reads the same cache.

export const zonesKey = ['zones'] as const
export const operatingSystemsKey = ['operating-systems'] as const
export const productsKey = ['products'] as const
/** Everything that reads VMs: search results, VM pages, counts and history. */
export const vmsKey = ['vms'] as const
export const auditKey = ['audit'] as const

export const useZones = () => useQuery({ queryKey: zonesKey, queryFn: ({ signal }) => listZones(signal) })

export const useOperatingSystems = () =>
  useQuery({ queryKey: operatingSystemsKey, queryFn: ({ signal }) => listOperatingSystems(signal) })

export const useProducts = (type?: ProductType) =>
  useQuery({ queryKey: [...productsKey, type ?? 'all'], queryFn: ({ signal }) => listProducts(type, signal) })

export const useUsers = () => useQuery({ queryKey: ['users'], queryFn: ({ signal }) => listUsers(signal) })
