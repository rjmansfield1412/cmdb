// Shapes of the CMDB HTTP API. JSON is camelCase and enums travel as strings.

export const environments = ['Production', 'Staging', 'Test', 'Development'] as const
export type DeploymentEnvironment = (typeof environments)[number]

export const osFamilies = ['Windows', 'Linux', 'Unix'] as const
export type OsFamily = (typeof osFamilies)[number]

export const productTypes = ['Middleware', 'Runtime', 'Database', 'Application', 'ContainerPlatform', 'Other'] as const
export type ProductType = (typeof productTypes)[number]

export const productTypeLabels: Record<ProductType, string> = {
  Middleware: 'Middleware',
  Runtime: 'Runtime',
  Database: 'Database',
  Application: 'Application',
  ContainerPlatform: 'Container platform',
  Other: 'Other',
}

/** Actions the audit log lists. Sign-ins and sign-outs are recorded but not listed yet. */
export const listedAuditActions = ['Created', 'Updated', 'Deleted'] as const
export type AuditAction = 'SignedIn' | 'SignedOut' | (typeof listedAuditActions)[number]

export const auditItemTypes = [
  'VirtualMachine',
  'InstalledSoftware',
  'AvailabilityZone',
  'OsCatalogEntry',
  'ProductCatalogEntry',
  'Application',
  'Team',
] as const
export type AuditItemType = 'User' | (typeof auditItemTypes)[number]

export const auditItemTypeLabels: Record<AuditItemType, string> = {
  User: 'User',
  VirtualMachine: 'Virtual machine',
  InstalledSoftware: 'Installed software',
  AvailabilityZone: 'Zone',
  OsCatalogEntry: 'Operating system',
  ProductCatalogEntry: 'Product',
  Application: 'Application',
  Team: 'Team',
}

export type User = { id: string; username: string; displayName: string }

export type Zone = { id: string; name: string; description: string | null; externalDomain: string | null }
export type ZoneInput = { name: string; description: string | null }

export type OsEntry = {
  id: string
  family: OsFamily
  vendor: string
  name: string
  edition: string | null
  majorVersion: string
  minorVersion: string | null
  eolDate: string | null
  displayName: string
}
export type OsEntryInput = Omit<OsEntry, 'id' | 'displayName'>

export type Product = { id: string; vendor: string | null; name: string; type: ProductType }
export type ProductInput = Omit<Product, 'id'>

/** How many VMs and applications use a catalogue entry. */
export type CatalogUsage = { virtualMachines: number; applications: number }

export type Team = { id: string; name: string; description: string | null }
export type TeamInput = Omit<Team, 'id'>
/** The team that owns a VM or application. */
export type TeamReference = Pick<Team, 'id' | 'name'>

export type InstalledSoftware = {
  id: string
  productId: string
  vendor: string | null
  productName: string
  productType: ProductType
  version: string
  installPath: string | null
}

export type VirtualMachine = {
  id: string
  name: string
  zone: { id: string; name: string }
  environment: DeploymentEnvironment
  operatingSystem: { id: string; displayName: string; family: OsFamily; build: string | null }
  owner: TeamReference | null
  description: string | null
  software: InstalledSoftware[]
}

export type RegisterVmInput = {
  name: string
  zoneId: string
  environment: DeploymentEnvironment
  operatingSystemId: string
  operatingSystemBuild: string | null
  ownerId: string | null
  description: string | null
}

export const vmSortFields = ['Name', 'Zone', 'Environment', 'OperatingSystem', 'Owner'] as const
export type VmSortField = (typeof vmSortFields)[number]

export type VmSummary = {
  id: string
  name: string
  zoneId: string
  zoneName: string
  environment: DeploymentEnvironment
  operatingSystemId: string
  operatingSystem: string
  operatingSystemBuild: string | null
  owner: TeamReference | null
  softwareCount: number
  /** For each product asked for with `versionsOf`: every version of it installed on this VM. */
  productVersions: Record<string, string[]>
  /** The applications with a component on this VM, by name. */
  applications: ApplicationReference[]
}

export type SearchCorrection = { term: string; matches: string[] }

export type VmSearchResult = {
  items: VmSummary[]
  totalCount: number
  page: number
  pageSize: number
  corrections: SearchCorrection[]
}

export type AuditEntry = {
  id: string
  at: string
  userId: string
  userDisplayName: string
  action: AuditAction
  itemType: AuditItemType
  itemId: string
  itemName: string
  virtualMachineId: string | null
  summary: string
}

export type AuditPage = { items: AuditEntry[]; totalCount: number; page: number; pageSize: number }

export const componentTypes = ['Web', 'Api', 'Worker', 'Database', 'Cache', 'Search', 'Other'] as const
export type ComponentType = (typeof componentTypes)[number]

export const componentTypeLabels: Record<ComponentType, string> = {
  Web: 'Web',
  Api: 'API',
  Worker: 'Worker',
  Database: 'Database',
  Cache: 'Cache',
  Search: 'Search',
  Other: 'Other',
}

export const exposures = ['External', 'Internal'] as const
export type Exposure = (typeof exposures)[number]

export type ApplicationReference = { id: string; name: string }

export type Placement = {
  id: string
  virtualMachineId: string
  virtualMachineName: string
  environment: DeploymentEnvironment
  software: { id: string; productId: string; productName: string; version: string } | null
}

export type Endpoint = {
  id: string
  url: string
  exposure: Exposure
  environment: DeploymentEnvironment
  siteName: string | null
  /** The component's VMs in this endpoint's environment. */
  virtualMachines: { id: string; name: string }[]
}
export type EndpointInput = Omit<Endpoint, 'id' | 'virtualMachines'>

export type ApplicationComponent = {
  id: string
  name: string
  type: ComponentType
  product: Product | null
  placements: Placement[]
  endpoints: Endpoint[]
}
export type ComponentInput = { name: string; type: ComponentType; productId: string | null }

export type ReviewReason = { id: string; at: string; by: string; what: string }

export type Application = {
  id: string
  name: string
  zone: { id: string; name: string }
  owner: TeamReference | null
  description: string | null
  components: ApplicationComponent[]
  dependsOn: ApplicationReference[]
  usedBy: ApplicationReference[]
  needsReview: boolean
  reviewReasons: ReviewReason[]
}
export type ApplicationInput = { name: string; zoneId: string; ownerId: string | null; description: string | null }

export const applicationSortFields = ['Name', 'Zone', 'Owner'] as const
export type ApplicationSortField = (typeof applicationSortFields)[number]

export type ApplicationSummary = {
  id: string
  name: string
  zoneId: string
  zoneName: string
  owner: TeamReference | null
  description: string | null
  componentCount: number
  needsReview: boolean
}

export type ApplicationSearchResult = {
  items: ApplicationSummary[]
  totalCount: number
  page: number
  pageSize: number
  corrections: SearchCorrection[]
}

/** What a copy to another zone could not bring along. */
export type LeftOut = {
  dependenciesLeftOut: string[]
  urlsLeftOut: { component: string; url: string; reason: 'External' | 'AlreadyUsed' }[]
}
export type CopiedApplication = LeftOut & { application: Application }

/** An application affected through others, nearest first. An empty route means it depends on the cause directly. */
export type AffectedApplication = ApplicationReference & { through: ApplicationReference[] }

export type ApplicationImpact = { affected: AffectedApplication[] }

export type VmImpact = {
  environment: DeploymentEnvironment
  placed: (ApplicationReference & { components: { id: string; name: string; type: ComponentType; /** Its other VMs in the same environment. */ othersInEnvironment: number }[] })[]
  indirect: AffectedApplication[]
}
