import {
  Button,
  Field,
  makeStyles,
  SearchBox,
  Select,
  Table,
  TableBody,
  TableCell,
  TableHeader,
  TableHeaderCell,
  TableRow,
  Text,
  tokens,
} from '@fluentui/react-components'
import { AddRegular, ColumnTripleRegular, DismissRegular } from '@fluentui/react-icons'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Fragment, useMemo, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { environments, productTypeLabels, productTypes, type Product, type VmSummary } from '../api/types'
import { searchVirtualMachines } from '../api/virtualMachines'
import { useOperatingSystems, useProducts, useTeams, useZones, vmsKey } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { useSearchText } from '../app/useSearchText'
import { ColumnPicker } from '../components/ColumnPicker'
import { DataState } from '../components/DataState'
import { PageHeader } from '../components/PageHeader'
import { QuerySelect } from '../components/QuerySelect'
import { Pager } from '../components/Pager'
import { SearchCorrections } from '../components/SearchCorrections'
import { SortHeaderCell } from '../components/SortHeaderCell'
import { sortVersions } from '../lib/versionSort'
import { loadSavedColumns, productIdOf, readView, saveColumns, vmColumns, writeView, type ColumnKey, type VmView } from '../lib/viewParams'
import { AppLink } from '../components/AppLink'

const pageSize = 50

const useStyles = makeStyles({
  search: { width: '100%', maxWidth: '640px', marginBottom: tokens.spacingVerticalM },
  filters: { display: 'flex', flexWrap: 'wrap', gap: tokens.spacingHorizontalM, alignItems: 'flex-end', marginBottom: tokens.spacingVerticalM },
  filter: { minWidth: '160px' },
  versions: { listStyle: 'none', margin: 0, padding: 0 },
  muted: { color: tokens.colorNeutralForeground3 },
  table: { minWidth: '640px' },
  scroll: { overflowX: 'auto' },
})

function Cell({ row, column }: { row: VmSummary; column: ColumnKey }) {
  const styles = useStyles()
  const productId = productIdOf(column)
  if (productId) {
    const versions = sortVersions(row.productVersions[productId] ?? [])
    if (versions.length === 0) return <span className={styles.muted}>—</span>
    return (
      <ul className={styles.versions}>
        {versions.map((v) => (
          <li key={v}>{v}</li>
        ))}
      </ul>
    )
  }
  switch (column) {
    case 'name':
      return (
        <AppLink to={`/virtual-machines/${row.id}`}>{row.name}</AppLink>
      )
    case 'environment':
      return row.environment
    case 'zone':
      return row.zoneName
    case 'os':
      return row.operatingSystem
    case 'build':
      return row.operatingSystemBuild
    case 'owner':
      return row.owner?.name
    case 'software':
      return row.softwareCount
    case 'applications':
      return row.applications.map((a, index) => (
        <Fragment key={a.id}>
          {index > 0 && ', '}
          <AppLink to={`/applications/${a.id}`}>{a.name}</AppLink>
        </Fragment>
      ))
    default:
      return null
  }
}

export function VmListPage() {
  usePageTitle('Virtual machines')
  const styles = useStyles()
  const navigate = useNavigate()
  const [params, setParams] = useSearchParams()
  const view = useMemo(() => readView(params, loadSavedColumns()), [params])
  const [picking, setPicking] = useState(false)

  const zones = useZones()
  const operatingSystems = useOperatingSystems()
  const products = useProducts()
  const teams = useTeams()

  const update = (change: Partial<VmView>, replace = false) => {
    const next = { ...view, page: 1, ...change }
    setParams(writeView(next), { replace })
  }
  // Replaces the address rather than adding a history entry per search.
  const [text, setText] = useSearchText(view.q, (q) => update({ q }, true))

  const versionsOf = view.columns.map(productIdOf).filter((id): id is string => id !== undefined)
  const request = {
    q: view.q.trim() || undefined,
    zone: view.zone,
    environment: view.environment,
    owner: view.owner,
    os: view.os,
    product: view.product,
    productType: view.productType,
    versionsOf,
    sort: view.sort,
    descending: view.descending,
    page: view.page,
    pageSize,
  }
  const search = useQuery({
    queryKey: [...vmsKey, 'search', request],
    queryFn: ({ signal }) => searchVirtualMachines(request, signal),
    placeholderData: keepPreviousData,
  })

  const productName = (id: string) => products.data?.find((p: Product) => p.id === id)?.name ?? 'Product'
  const header = (column: ColumnKey) => {
    const id = productIdOf(column)
    return id ? productName(id) : vmColumns.find((c) => c.key === column)?.label
  }
  const sortOf = (column: ColumnKey) => vmColumns.find((c) => c.key === column && 'sort' in c)

  const filtered = Boolean(view.q.trim() || view.zone || view.environment || view.owner || view.os || view.product || view.productType)

  return (
    <section>
      <PageHeader title="Virtual machines">
        <Button icon={<ColumnTripleRegular />} onClick={() => setPicking(true)}>
          Columns
        </Button>
        <Button appearance="primary" icon={<AddRegular />} onClick={() => navigate('/virtual-machines/new')}>
          New VM
        </Button>
      </PageHeader>

      <SearchBox
        className={styles.search}
        size="large"
        aria-label="Search virtual machines"
        placeholder="Search by name, owner, OS, software, application or URL"
        value={text}
        onChange={(_, d) => setText(d.value)}
      />

      <div className={styles.filters}>
        <QuerySelect
          label="Zone"
          className={styles.filter}
          query={zones}
          value={view.zone ?? ''}
          emptyOption="Any zone"
          option={(z) => ({ value: z.id, label: z.name })}
          onChange={(v) => update({ zone: v || undefined })}
        />
        <Field label="Environment" className={styles.filter}>
          <Select value={view.environment ?? ''} onChange={(_, d) => update({ environment: environments.find((e) => e === d.value) })}>
            <option value="">Any environment</option>
            {environments.map((e) => (
              <option key={e} value={e}>
                {e}
              </option>
            ))}
          </Select>
        </Field>
        <QuerySelect
          label="Owner"
          className={styles.filter}
          query={teams}
          value={view.owner ?? ''}
          emptyOption="Any owner"
          option={(t) => ({ value: t.id, label: t.name })}
          onChange={(v) => update({ owner: v || undefined })}
        />
        <QuerySelect
          label="Operating system"
          className={styles.filter}
          query={operatingSystems}
          value={view.os ?? ''}
          emptyOption="Any operating system"
          option={(o) => ({ value: o.id, label: o.displayName })}
          onChange={(v) => update({ os: v || undefined })}
        />
        <QuerySelect
          label="Product"
          className={styles.filter}
          query={products}
          value={view.product ?? ''}
          emptyOption="Any product"
          option={(p) => ({ value: p.id, label: p.name })}
          onChange={(v) => update({ product: v || undefined })}
        />
        <Field label="Product type" className={styles.filter}>
          <Select value={view.productType ?? ''} onChange={(_, d) => update({ productType: productTypes.find((t) => t === d.value) })}>
            <option value="">Any type</option>
            {productTypes.map((t) => (
              <option key={t} value={t}>
                {productTypeLabels[t]}
              </option>
            ))}
          </Select>
        </Field>
        {filtered && (
          <Button
            appearance="subtle"
            icon={<DismissRegular />}
            onClick={() => {
              setText('')
              update({ q: '', zone: undefined, environment: undefined, owner: undefined, os: undefined, product: undefined, productType: undefined })
            }}
          >
            Clear filters
          </Button>
        )}
      </div>

      <DataState
        query={search}
        loadingLabel="Searching…"
        isEmpty={(r) => r.totalCount === 0}
        empty={filtered ? 'No virtual machines match this search.' : 'No virtual machines yet. Add one with New VM.'}
      >
        {(result) => (
          <>
            <SearchCorrections corrections={result.corrections} />
            {result.items.length === 0 && <Text role="status">This page is past the end of the results.</Text>}
            <div className={styles.scroll}>
              <Table aria-label="Virtual machines" size="small" sortable className={styles.table}>
                <TableHeader>
                  <TableRow>
                    {view.columns.map((column) => {
                      const sortable = sortOf(column)
                      if (!sortable || !('sort' in sortable)) return <TableHeaderCell key={column}>{header(column)}</TableHeaderCell>
                      return <SortHeaderCell key={column} label={sortable.label} field={sortable.sort} view={view} onSort={update} />
                    })}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {result.items.map((row) => (
                    <TableRow key={row.id}>
                      {view.columns.map((column) => (
                        <TableCell key={column}>
                          <Cell row={row} column={column} />
                        </TableCell>
                      ))}
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </div>
            <Pager page={result.page} pageSize={result.pageSize} totalCount={result.totalCount} label="virtual machines" onChange={(page) => update({ page })} />
          </>
        )}
      </DataState>

      <ColumnPicker
          open={picking}
          columns={view.columns}
          products={products}
          onCancel={() => setPicking(false)}
          onApply={(columns) => {
            saveColumns(columns)
            setPicking(false)
            update({ columns, page: view.page })
          }}
        />
    </section>
  )
}
