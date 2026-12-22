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
}

export type User = { id: string; username: string; displayName: string }

export type Zone = { id: string; name: string; description: string | null }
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
  owner: string | null
  description: string | null
  software: InstalledSoftware[]
}

export type RegisterVmInput = {
  name: string
  zoneId: string
  environment: DeploymentEnvironment
  operatingSystemId: string
  operatingSystemBuild: string | null
  owner: string | null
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
  owner: string | null
  softwareCount: number
  /** For each product asked for with `versionsOf`: every version of it installed on this VM. */
  productVersions: Record<string, string[]>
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
