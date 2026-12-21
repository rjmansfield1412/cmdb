import type { OsEntry, Product, VirtualMachine, VmSearchResult, VmSummary, Zone } from '../api/types'

export const zoneEast: Zone = { id: '22222222-2222-2222-2222-222222222222', name: 'US-East', description: null }
export const zoneWest: Zone = { id: '66666666-6666-6666-6666-666666666666', name: 'US-West', description: null }

export const rhel: OsEntry = {
  id: '33333333-3333-3333-3333-333333333333',
  family: 'Linux',
  vendor: 'Red Hat',
  name: 'Red Hat Enterprise Linux',
  edition: null,
  majorVersion: '9',
  minorVersion: '4',
  eolDate: null,
  displayName: 'Red Hat Enterprise Linux 9.4',
}

export const redis: Product = { id: '44444444-4444-4444-4444-444444444444', vendor: 'Redis Ltd', name: 'Redis', type: 'Database' }
export const elastic: Product = { id: '55555555-5555-5555-5555-555555555555', vendor: 'Elastic', name: 'Elasticsearch', type: 'Database' }

export const summary = (overrides: Partial<VmSummary> = {}): VmSummary => ({
  id: '77777777-7777-7777-7777-777777777777',
  name: 'cache-01',
  zoneId: zoneEast.id,
  zoneName: zoneEast.name,
  environment: 'Production',
  operatingSystemId: rhel.id,
  operatingSystem: rhel.displayName,
  operatingSystemBuild: '5.14.0-427.el9',
  owner: 'Platform team',
  softwareCount: 2,
  productVersions: {},
  ...overrides,
})

export const searchResult = (items: VmSummary[], overrides: Partial<VmSearchResult> = {}): VmSearchResult => ({
  items,
  totalCount: items.length,
  page: 1,
  pageSize: 50,
  corrections: [],
  ...overrides,
})

export const vm = (overrides: Partial<VirtualMachine> = {}): VirtualMachine => ({
  id: '77777777-7777-7777-7777-777777777777',
  name: 'cache-01',
  zone: { id: zoneEast.id, name: zoneEast.name },
  environment: 'Production',
  operatingSystem: { id: rhel.id, displayName: rhel.displayName, family: 'Linux', build: '5.14.0-427.el9' },
  owner: 'Platform team',
  description: 'Session cache',
  software: [
    { id: '88888888-8888-8888-8888-888888888888', productId: redis.id, vendor: redis.vendor, productName: 'Redis', productType: 'Database', version: '7.2.4', installPath: '/opt/redis' },
  ],
  ...overrides,
})

/** Reference data every VM screen reads. */
export const referenceRoutes = {
  'GET /api/zones': [zoneEast, zoneWest],
  'GET /api/catalog/operating-systems': [rhel],
  'GET /api/catalog/products': [elastic, redis],
}
