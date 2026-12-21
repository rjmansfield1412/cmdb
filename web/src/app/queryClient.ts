import { MutationCache, QueryClient, type DefaultOptions } from '@tanstack/react-query'
import { auditKey } from './queries'

/**
 * The app's query cache. Every successful change writes an audit entry on the server, so any mutation marks the
 * audit log stale.
 */
export function createQueryClient(defaultOptions: DefaultOptions = {}): QueryClient {
  const client: QueryClient = new QueryClient({
    defaultOptions,
    mutationCache: new MutationCache({ onSuccess: () => client.invalidateQueries({ queryKey: auditKey }) }),
  })
  return client
}
