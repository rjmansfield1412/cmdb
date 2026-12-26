import type { UseQueryResult } from '@tanstack/react-query'
import type { CatalogUsage } from '../api/types'

export const totalUses = (usage: CatalogUsage | undefined) => (usage ? usage.virtualMachines + usage.applications : 0)

/** Whether an edit needs a yes: what people see changes, and something uses the entry or may do. */
export const needsYes = (usage: UseQueryResult<CatalogUsage>, shownChanges: boolean) =>
  shownChanges && !usage.isError && (usage.isFetching || totalUses(usage.data) > 0)
