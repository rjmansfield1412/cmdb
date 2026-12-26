import { applicationSortFields, environments, type ApplicationSortField, type DeploymentEnvironment } from '../api/types'
import { idParam, oneOf, pageParam } from './viewParams'

/** The application list's search, filters, sort and page, kept in the address. */
export type ApplicationView = {
  q: string
  zone: string | undefined
  environment: DeploymentEnvironment | undefined
  /** The owning team's id. */
  owner: string | undefined
  needsReview: boolean | undefined
  sort: ApplicationSortField
  descending: boolean
  page: number
}

export function readApplicationView(params: URLSearchParams): ApplicationView {
  const review = params.get('review')
  return {
    q: params.get('q') ?? '',
    zone: idParam(params.get('zone')),
    environment: oneOf(environments, params.get('environment')),
    owner: idParam(params.get('owner')),
    needsReview: review === 'yes' ? true : review === 'no' ? false : undefined,
    sort: oneOf(applicationSortFields, params.get('sort')) ?? 'Name',
    descending: params.get('desc') === '1',
    page: pageParam(params.get('page')),
  }
}

/** The address for a view, leaving out anything at its default. */
export function writeApplicationView(view: ApplicationView): URLSearchParams {
  const params = new URLSearchParams()
  if (view.q.trim()) params.set('q', view.q)
  if (view.zone) params.set('zone', view.zone)
  if (view.environment) params.set('environment', view.environment)
  if (view.owner) params.set('owner', view.owner)
  if (view.needsReview !== undefined) params.set('review', view.needsReview ? 'yes' : 'no')
  if (view.sort !== 'Name') params.set('sort', view.sort)
  if (view.descending) params.set('desc', '1')
  if (view.page > 1) params.set('page', String(view.page))
  return params
}
