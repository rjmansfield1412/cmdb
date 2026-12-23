import { Table, TableBody, TableCell, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import { keepPreviousData, useQuery, type QueryKey } from '@tanstack/react-query'
import { useState } from 'react'
import type { AuditPage } from '../api/types'
import { formatWhen } from '../lib/dates'
import { DataState } from './DataState'
import { Pager } from './Pager'
import { Section } from './Section'

/** One item's audit entries, newest first. `load` reads a page of them and `queryKey` says whose they are. */
export function HistorySection({ queryKey, load }: { queryKey: QueryKey; load: (page: number, signal: AbortSignal) => Promise<AuditPage> }) {
  const [page, setPage] = useState(1)
  const history = useQuery({
    queryKey: [...queryKey, page],
    queryFn: ({ signal }) => load(page, signal),
    placeholderData: keepPreviousData,
  })

  return (
    <Section title="History">
      <DataState query={history} loadingLabel="Loading history…" isEmpty={(h) => h.items.length === 0} empty="No changes recorded yet.">
        {(result) => (
          <>
            <Table aria-label="History" size="small">
              <TableHeader>
                <TableRow>
                  <TableHeaderCell>When</TableHeaderCell>
                  <TableHeaderCell>Who</TableHeaderCell>
                  <TableHeaderCell>What</TableHeaderCell>
                  <TableHeaderCell>Item</TableHeaderCell>
                </TableRow>
              </TableHeader>
              <TableBody>
                {result.items.map((e) => (
                  <TableRow key={e.id}>
                    <TableCell>
                      <time dateTime={e.at}>{formatWhen(e.at)}</time>
                    </TableCell>
                    <TableCell>{e.userDisplayName}</TableCell>
                    <TableCell>{e.summary}</TableCell>
                    <TableCell>{e.itemName}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
            <Pager page={result.page} pageSize={result.pageSize} totalCount={result.totalCount} label="changes" onChange={setPage} />
          </>
        )}
      </DataState>
    </Section>
  )
}
