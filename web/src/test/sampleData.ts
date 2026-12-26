import type { Application, ApplicationSearchResult, ApplicationSummary, OsEntry, Product, Team, VirtualMachine, VmImpact, VmSearchResult, VmSummary, Zone } from '../api/types'

export const zoneEast: Zone = { id: '22222222-2222-2222-2222-222222222222', name: 'US-East', description: null, externalDomain: 'useast.example.com' }
export const zoneWest: Zone = { id: '66666666-6666-6666-6666-666666666666', name: 'US-West', description: null, externalDomain: null }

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

export const platformTeam: Team = { id: 'd1d1d1d1-d1d1-d1d1-d1d1-d1d1d1d1d1d1', name: 'Platform team', description: 'Shared services' }
export const tenantTeam: Team = { id: 'd2d2d2d2-d2d2-d2d2-d2d2-d2d2d2d2d2d2', name: 'Tenant team', description: null }
const ref = ({ id, name }: Team) => ({ id, name })

export const summary = (overrides: Partial<VmSummary> = {}): VmSummary => ({
  id: '77777777-7777-7777-7777-777777777777',
  name: 'cache-01',
  zoneId: zoneEast.id,
  zoneName: zoneEast.name,
  environment: 'Production',
  operatingSystemId: rhel.id,
  operatingSystem: rhel.displayName,
  operatingSystemBuild: '5.14.0-427.el9',
  owner: ref(platformTeam),
  softwareCount: 2,
  productVersions: {},
  applications: [],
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

export const noImpact: VmImpact = { environment: 'Production', placed: [], indirect: [] }

export const vm = (overrides: Partial<VirtualMachine> = {}): VirtualMachine => ({
  id: '77777777-7777-7777-7777-777777777777',
  name: 'cache-01',
  zone: { id: zoneEast.id, name: zoneEast.name },
  environment: 'Production',
  operatingSystem: { id: rhel.id, displayName: rhel.displayName, family: 'Linux', build: '5.14.0-427.el9' },
  owner: ref(platformTeam),
  description: 'Session cache',
  software: [
    { id: '88888888-8888-8888-8888-888888888888', productId: redis.id, vendor: redis.vendor, productName: 'Redis', productType: 'Database', version: '7.2.4', installPath: '/opt/redis' },
  ],
  ...overrides,
})

const dtaId = 'a1a1a1a1-a1a1-a1a1-a1a1-a1a1a1a1a1a1'

export const applicationSummary = (overrides: Partial<ApplicationSummary> = {}): ApplicationSummary => ({
  id: dtaId,
  name: 'DTA',
  zoneId: zoneEast.id,
  zoneName: zoneEast.name,
  owner: ref(tenantTeam),
  description: null,
  componentCount: 2,
  needsReview: false,
  ...overrides,
})

export const applicationResult = (items: ApplicationSummary[], overrides: Partial<ApplicationSearchResult> = {}): ApplicationSearchResult => ({
  items,
  totalCount: items.length,
  page: 1,
  pageSize: 50,
  corrections: [],
  ...overrides,
})

/** DTA in US-East: a web front end with a production VM and URL, and a Redis cache with neither. */
export const application = (overrides: Partial<Application> = {}): Application => ({
  id: dtaId,
  name: 'DTA',
  zone: { id: zoneEast.id, name: zoneEast.name },
  owner: ref(tenantTeam),
  description: 'Tenant app',
  components: [
    {
      id: 'c1c1c1c1-c1c1-c1c1-c1c1-c1c1c1c1c1c1',
      name: 'Front end',
      type: 'Web',
      product: null,
      placements: [{ id: 'p1', virtualMachineId: 'vm-1', virtualMachineName: 'web-01', environment: 'Production', software: null }],
      endpoints: [
        { id: 'e1', url: 'https://dta.useast.example.com', exposure: 'External', environment: 'Production', siteName: 'DTA site', virtualMachines: [{ id: 'vm-1', name: 'web-01' }] },
        { id: 'e2', url: 'https://dta-test.internal/app', exposure: 'Internal', environment: 'Test', siteName: null, virtualMachines: [] },
      ],
    },
    { id: 'c2c2c2c2-c2c2-c2c2-c2c2-c2c2c2c2c2c2', name: 'Session cache', type: 'Cache', product: redis, placements: [], endpoints: [] },
  ],
  dependsOn: [{ id: 'app-elastic', name: 'Search platform' }],
  usedBy: [{ id: 'app-billing', name: 'Billing' }],
  needsReview: false,
  reviewReasons: [],
  ...overrides,
})

/** Reference data every VM screen reads. */
export const referenceRoutes = {
  'GET /api/zones': [zoneEast, zoneWest],
  'GET /api/catalog/operating-systems': [rhel],
  'GET /api/catalog/products': [elastic, redis],
  'GET /api/catalog/teams': [platformTeam, tenantTeam],
}
