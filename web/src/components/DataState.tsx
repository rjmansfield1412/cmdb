import { Button, MessageBar, MessageBarActions, MessageBarBody, MessageBarTitle, Spinner, Text } from '@fluentui/react-components'
import type { UseQueryResult } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { errorMessage } from '../api/client'

type Props<T> = {
  query: UseQueryResult<T>
  loadingLabel?: string
  /** Shown instead of the content when this returns true for the data. */
  isEmpty?: (data: T) => boolean
  empty?: ReactNode
  children: (data: T) => ReactNode
}

/** Loading, error and empty states for a query, the same everywhere. */
export function DataState<T>({ query, loadingLabel = 'Loading…', isEmpty, empty, children }: Props<T>) {
  if (query.isPending) return <Spinner size="small" label={loadingLabel} role="status" />
  if (query.isError) return <ErrorMessage error={query.error} onRetry={() => void query.refetch()} />
  if (isEmpty?.(query.data)) return <Text role="status">{empty ?? 'Nothing here yet.'}</Text>
  return <>{children(query.data)}</>
}

export function ErrorMessage({ error, onRetry, title = 'Something went wrong' }: { error: unknown; onRetry?: () => void; title?: string }) {
  return (
    <MessageBar intent="error" role="alert">
      <MessageBarBody>
        <MessageBarTitle>{title}</MessageBarTitle>
        {errorMessage(error)}
      </MessageBarBody>
      {onRetry && (
        <MessageBarActions>
          <Button onClick={onRetry}>Try again</Button>
        </MessageBarActions>
      )}
    </MessageBar>
  )
}
