import { Button, Field, Input, makeStyles, Select, Table, TableBody, TableCell, TableHeader, TableHeaderCell, TableRow, tokens } from '@fluentui/react-components'
import { DismissRegular } from '@fluentui/react-icons'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useSearchParams } from 'react-router'
import { getAuditLog, type AuditSearch } from '../api/audit'
import { auditItemTypeLabels, auditItemTypes, listedAuditActions, type AuditEntry } from '../api/types'
import { auditKey, useOperatingSystems, useProducts, useTeams, useUsers, useZones } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { DataState } from '../components/DataState'
import { PageHeader } from '../components/PageHeader'
import { QuerySelect } from '../components/QuerySelect'
import { Pager } from '../components/Pager'
import { formatWhen } from '../lib/dates'
import { AppLink } from '../components/AppLink'

const useStyles = makeStyles({
  filters: { display: 'flex', flexWrap: 'wrap', gap: tokens.spacingHorizontalM, alignItems: 'flex-end', marginBottom: tokens.spacingVerticalM },
  filter: { minWidth: '160px' },
})

const date = /^\d{4}-\d{2}-\d{2}$/

function readSearch(params: URLSearchParams): AuditSearch {
  const page = Number.parseInt(params.get('page') ?? '', 10)
  const pick = (key: string) => params.get(key) || undefined
  return {
    user: pick('user'),
    action: listedAuditActions.find((a) => a === params.get('action')),
    itemType: auditItemTypes.find((t) => t === params.get('itemType')),
    from: date.test(params.get('from') ?? '') ? pick('from') : undefined,
    to: date.test(params.get('to') ?? '') ? pick('to') : undefined,
    page: Number.isFinite(page) && page > 1 ? page : 1,
  }
}

function writeSearch(search: AuditSearch): URLSearchParams {
  const params = new URLSearchParams()
  for (const key of ['user', 'action', 'itemType', 'from', 'to'] as const) {
    const value = search[key]
    if (value) params.set(key, value)
  }
  if (search.page && search.page > 1) params.set('page', String(search.page))
  return params
}

/** Links an entry to its item: VMs, their software and applications to their page (which shows the history of a deleted one), catalogue entries to their list while they exist. */
function ItemLink({ entry }: { entry: AuditEntry }) {
  const zones = useZones()
  const operatingSystems = useOperatingSystems()
  const products = useProducts()
  const teams = useTeams()
  const to = (() => {
    if (entry.virtualMachineId) return `/virtual-machines/${entry.virtualMachineId}`
    if (entry.itemType === 'Application') return `/applications/${entry.itemId}`
    if (entry.itemType === 'AvailabilityZone' && zones.data?.some((z) => z.id === entry.itemId)) return '/zones'
    if (entry.itemType === 'OsCatalogEntry' && operatingSystems.data?.some((o) => o.id === entry.itemId)) return '/operating-systems'
    if (entry.itemType === 'ProductCatalogEntry' && products.data?.some((p) => p.id === entry.itemId)) return '/products'
    if (entry.itemType === 'Team' && teams.data?.some((t) => t.id === entry.itemId)) return '/teams'
    return undefined
  })()
  if (!to) return <>{entry.itemName}</>
  return (
    <AppLink to={to}>{entry.itemName}</AppLink>
  )
}

export function AuditLogPage() {
  usePageTitle('Audit log')
  const styles = useStyles()
  const [params, setParams] = useSearchParams()
  const search = readSearch(params)
  const users = useUsers()
  const log = useQuery({
    queryKey: [...auditKey, search],
    queryFn: ({ signal }) => getAuditLog(search, signal),
    placeholderData: keepPreviousData,
  })

  const update = (change: Partial<AuditSearch>) => setParams(writeSearch({ ...search, page: 1, ...change }), { replace: true })
  const filtered = Boolean(search.user || search.action || search.itemType || search.from || search.to)

  return (
    <section>
      <PageHeader title="Audit log" />
      <div className={styles.filters}>
        <QuerySelect
          label="Person"
          className={styles.filter}
          query={users}
          value={search.user ?? ''}
          emptyOption="Anyone"
          option={(u) => ({ value: u.id, label: u.displayName })}
          onChange={(v) => update({ user: v || undefined })}
        />
        <Field label="Action" className={styles.filter}>
          <Select value={search.action ?? ''} onChange={(_, d) => update({ action: listedAuditActions.find((a) => a === d.value) })}>
            <option value="">Any action</option>
            {listedAuditActions.map((a) => (
              <option key={a} value={a}>
                {a}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Item type" className={styles.filter}>
          <Select value={search.itemType ?? ''} onChange={(_, d) => update({ itemType: auditItemTypes.find((t) => t === d.value) })}>
            <option value="">Any item</option>
            {auditItemTypes.map((t) => (
              <option key={t} value={t}>
                {auditItemTypeLabels[t]}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="From" className={styles.filter}>
          <Input type="date" value={search.from ?? ''} onChange={(_, d) => update({ from: d.value || undefined })} />
        </Field>
        <Field label="To" className={styles.filter}>
          <Input type="date" value={search.to ?? ''} onChange={(_, d) => update({ to: d.value || undefined })} />
        </Field>
        {filtered && (
          <Button appearance="subtle" icon={<DismissRegular />} onClick={() => setParams({}, { replace: true })}>
            Clear filters
          </Button>
        )}
      </div>
      <DataState
        query={log}
        loadingLabel="Loading the audit log…"
        isEmpty={(l) => l.items.length === 0}
        empty={filtered ? 'No changes match these filters.' : 'No changes recorded yet.'}
      >
        {(result) => (
          <>
            <Table aria-label="Audit log" size="small">
              <TableHeader>
                <TableRow>
                  <TableHeaderCell>When</TableHeaderCell>
                  <TableHeaderCell>Who</TableHeaderCell>
                  <TableHeaderCell>Action</TableHeaderCell>
                  <TableHeaderCell>Item type</TableHeaderCell>
                  <TableHeaderCell>Item</TableHeaderCell>
                  <TableHeaderCell>Summary</TableHeaderCell>
                </TableRow>
              </TableHeader>
              <TableBody>
                {result.items.map((e) => (
                  <TableRow key={e.id}>
                    <TableCell>
                      <time dateTime={e.at}>{formatWhen(e.at)}</time>
                    </TableCell>
                    <TableCell>{e.userDisplayName}</TableCell>
                    <TableCell>{e.action}</TableCell>
                    <TableCell>{auditItemTypeLabels[e.itemType]}</TableCell>
                    <TableCell>
                      <ItemLink entry={e} />
                    </TableCell>
                    <TableCell>{e.summary}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
            <Pager page={result.page} pageSize={result.pageSize} totalCount={result.totalCount} label="entries" onChange={(page) => update({ page })} />
          </>
        )}
      </DataState>
    </section>
  )
}
