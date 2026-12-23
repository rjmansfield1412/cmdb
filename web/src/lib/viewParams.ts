import { environments, productTypes, vmSortFields, type DeploymentEnvironment, type ProductType, type VmSortField } from '../api/types'

/** Columns every VM row has. The name is always shown. */
export const vmColumns = [
  { key: 'name', label: 'Name', sort: 'Name' },
  { key: 'environment', label: 'Environment', sort: 'Environment' },
  { key: 'zone', label: 'Zone', sort: 'Zone' },
  { key: 'os', label: 'Operating system', sort: 'OperatingSystem' },
  { key: 'build', label: 'Build' },
  { key: 'owner', label: 'Owner', sort: 'Owner' },
  { key: 'software', label: 'Software' },
  { key: 'applications', label: 'Applications' },
] as const satisfies readonly { key: string; label: string; sort?: VmSortField }[]

export type VmColumnKey = (typeof vmColumns)[number]['key']
/** A VM column, or `p.<product id>` for the installed versions of a catalogue product. */
export type ColumnKey = VmColumnKey | `p.${string}`

export const defaultColumns: ColumnKey[] = ['name', 'environment', 'zone', 'os', 'owner']

/** The search API returns versions for at most this many products. */
export const maxProductColumns = 10

const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

export const productColumn = (productId: string): ColumnKey => `p.${productId}`

/** The product id of a product column, or undefined for a VM column. */
export const productIdOf = (column: ColumnKey): string | undefined => (column.startsWith('p.') ? column.slice(2) : undefined)

export type VmView = {
  q: string
  zone: string | undefined
  environment: DeploymentEnvironment | undefined
  /** The owning team's id. */
  owner: string | undefined
  os: string | undefined
  product: string | undefined
  productType: ProductType | undefined
  sort: VmSortField
  descending: boolean
  page: number
  columns: ColumnKey[]
}

/** The value if it is one of the known ones. */
export function oneOf<T extends string>(values: readonly T[], value: string | null): T | undefined {
  return values.find((v) => v === value)
}

/** An id from the address, or undefined if it isn't one. */
export const idParam = (value: string | null) => (value && guid.test(value) ? value : undefined)

/** A page number from the address, 1 if it isn't one. */
export function pageParam(value: string | null): number {
  const page = Number.parseInt(value ?? '', 10)
  return Number.isFinite(page) && page > 1 ? page : 1
}

/** Keeps known columns once each, name first, and at most ten product columns. */
export function cleanColumns(columns: readonly string[]): ColumnKey[] {
  const known = new Set<string>(vmColumns.map((c) => c.key))
  const result: ColumnKey[] = ['name']
  let products = 0
  for (const column of columns) {
    if (result.includes(column as ColumnKey)) continue
    if (known.has(column)) result.push(column as ColumnKey)
    else if (column.startsWith('p.') && guid.test(column.slice(2)) && products < maxProductColumns) {
      result.push(column as ColumnKey)
      products++
    }
  }
  return result
}

export function readView(params: URLSearchParams, savedColumns?: readonly ColumnKey[]): VmView {
  const cols = params.get('cols')
  return {
    q: params.get('q') ?? '',
    zone: idParam(params.get('zone')),
    environment: oneOf(environments, params.get('environment')),
    owner: idParam(params.get('owner')),
    os: idParam(params.get('os')),
    product: idParam(params.get('product')),
    productType: oneOf(productTypes, params.get('productType')),
    sort: oneOf(vmSortFields, params.get('sort')) ?? 'Name',
    descending: params.get('desc') === '1',
    page: pageParam(params.get('page')),
    columns: cols !== null ? cleanColumns(cols.split(',')) : savedColumns ? cleanColumns(savedColumns) : defaultColumns,
  }
}

/** The address for a view, leaving out anything at its default. */
export function writeView(view: VmView): URLSearchParams {
  const params = new URLSearchParams()
  const set = (key: string, value: string | undefined) => {
    if (value) params.set(key, value)
  }
  set('q', view.q.trim() ? view.q : undefined)
  set('zone', view.zone)
  set('environment', view.environment)
  set('owner', view.owner)
  set('os', view.os)
  set('product', view.product)
  set('productType', view.productType)
  set('sort', view.sort === 'Name' ? undefined : view.sort)
  set('desc', view.descending ? '1' : undefined)
  set('page', view.page > 1 ? String(view.page) : undefined)
  const sameAsDefault = view.columns.length === defaultColumns.length && view.columns.every((c, i) => c === defaultColumns[i])
  set('cols', sameAsDefault ? undefined : view.columns.join(','))
  return params
}

const savedColumnsKey = 'cmdb.vmColumns'

export function loadSavedColumns(): ColumnKey[] | undefined {
  try {
    const saved: unknown = JSON.parse(localStorage.getItem(savedColumnsKey) ?? 'null')
    return Array.isArray(saved) ? cleanColumns(saved.filter((c): c is string => typeof c === 'string')) : undefined
  } catch {
    return undefined
  }
}

export function saveColumns(columns: readonly ColumnKey[]): void {
  localStorage.setItem(savedColumnsKey, JSON.stringify(columns))
}
