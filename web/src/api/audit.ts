import { request, toQueryString } from './client'
import type { AuditAction, AuditItemType, AuditPage } from './types'

export type AuditSearch = {
  user?: string
  action?: AuditAction
  itemType?: AuditItemType
  /** First day, yyyy-mm-dd (UTC), inclusive. */
  from?: string
  /** Last day, yyyy-mm-dd (UTC), inclusive. */
  to?: string
  page?: number
  pageSize?: number
}

export const getAuditLog = (search: AuditSearch, signal?: AbortSignal) =>
  request<AuditPage>('GET', `/api/audit${toQueryString(search)}`, undefined, signal)
