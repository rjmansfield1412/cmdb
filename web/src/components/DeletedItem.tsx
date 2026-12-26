import { makeStyles, MessageBar, MessageBarBody, MessageBarTitle, Spinner, tokens } from '@fluentui/react-components'
import { useQuery, type QueryKey } from '@tanstack/react-query'
import { ApiError } from '../api/client'
import type { AuditItemType, AuditPage } from '../api/types'
import { usePageTitle } from '../app/usePageTitle'
import { formatWhen } from '../lib/dates'
import { DataState } from './DataState'
import { HistorySection } from './HistorySection'
import { PageHeader } from './PageHeader'

const useStyles = makeStyles({ stack: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalM } })

/**
 * Shown at the address of a VM or application that isn't there: who deleted it and when, with its history, or that
 * there never was one.
 */
export function DeletedItem({ noun, itemType, queryKey, load }: {
  noun: 'virtual machine' | 'application'
  itemType: AuditItemType
  queryKey: QueryKey
  load: (page: number, signal: AbortSignal) => Promise<AuditPage>
}) {
  const styles = useStyles()
  // The same query as the history's first page, which holds the deletion because nothing can follow it.
  const history = useQuery({ queryKey: [...queryKey, 1], queryFn: ({ signal }) => load(1, signal), staleTime: 0 })
  const deletion = history.data?.items.find((e) => e.itemType === itemType && e.action === 'Deleted')
  const title = deletion?.itemName ?? `${noun[0].toLocaleUpperCase()}${noun.slice(1)}`
  usePageTitle(title)

  if (history.error instanceof ApiError && history.error.isNotFound) {
    return (
      <>
        <PageHeader title={title} />
        <MessageBar intent="warning">
          <MessageBarBody>
            <MessageBarTitle>No {noun} found at this address</MessageBarTitle>
            Check the link, or search for it in the list.
          </MessageBarBody>
        </MessageBar>
      </>
    )
  }

  // A page read before the deletion doesn't have it, so wait for a new one before saying nobody is known to have done it.
  if (!deletion && !history.isFetchedAfterMount) return <Spinner size="small" label="Looking for its history…" role="status" />

  return (
    <>
      <PageHeader title={title} />
      <DataState query={history}>
        {() => (
          <div className={styles.stack}>
            <MessageBar intent="warning" layout="multiline">
              <MessageBarBody>
                <MessageBarTitle>{deletion ? `This ${noun} was deleted` : `This ${noun} no longer exists`}</MessageBarTitle>
                {deletion && (
                  <span>
                    {deletion.userDisplayName} deleted it on {formatWhen(deletion.at)}.
                  </span>
                )}
              </MessageBarBody>
            </MessageBar>
            <HistorySection queryKey={queryKey} load={load} />
          </div>
        )}
      </DataState>
    </>
  )
}
