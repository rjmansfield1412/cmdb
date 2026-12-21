import { makeStyles, Subtitle2, Table, TableBody, TableCell, TableHeader, TableHeaderCell, TableRow, tokens } from '@fluentui/react-components'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useId, useState } from 'react'
import { getVirtualMachineHistory } from '../../api/virtualMachines'
import { vmsKey } from '../../app/queries'
import { DataState } from '../../components/DataState'
import { Pager } from '../../components/Pager'
import { formatWhen } from '../../lib/dates'

const useStyles = makeStyles({
  root: { border: `1px solid ${tokens.colorNeutralStroke2}`, borderRadius: tokens.borderRadiusMedium, padding: tokens.spacingHorizontalM },
  heading: { margin: 0, marginBottom: tokens.spacingVerticalS },
})

/** The VM's own audit entries and its installed software's, newest first. */
export function HistorySection({ vmId }: { vmId: string }) {
  const styles = useStyles()
  const headingId = useId()
  const [page, setPage] = useState(1)
  const history = useQuery({
    queryKey: [...vmsKey, 'history', vmId, page],
    queryFn: ({ signal }) => getVirtualMachineHistory(vmId, page, signal),
    placeholderData: keepPreviousData,
  })

  return (
    <section className={styles.root} aria-labelledby={headingId}>
      <h2 className={styles.heading}>
        <Subtitle2 id={headingId}>History</Subtitle2>
      </h2>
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
    </section>
  )
}
