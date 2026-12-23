import {
  Badge,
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
import { AddRegular, DismissRegular } from '@fluentui/react-icons'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router'
import { searchApplications } from '../api/applications'
import { environments } from '../api/types'
import { applicationsKey, useTeams, useZones } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { useSearchText } from '../app/useSearchText'
import { AppLink } from '../components/AppLink'
import { DataState } from '../components/DataState'
import { PageHeader } from '../components/PageHeader'
import { Pager } from '../components/Pager'
import { QuerySelect } from '../components/QuerySelect'
import { SearchCorrections } from '../components/SearchCorrections'
import { SortHeaderCell } from '../components/SortHeaderCell'
import { readApplicationView, writeApplicationView, type ApplicationView } from '../lib/applicationView'

const pageSize = 50

const useStyles = makeStyles({
  search: { width: '100%', maxWidth: '640px', marginBottom: tokens.spacingVerticalM },
  filters: { display: 'flex', flexWrap: 'wrap', gap: tokens.spacingHorizontalM, alignItems: 'flex-end', marginBottom: tokens.spacingVerticalM },
  filter: { minWidth: '160px' },
  table: { minWidth: '640px' },
  scroll: { overflowX: 'auto' },
})

export function ApplicationListPage() {
  usePageTitle('Applications')
  const styles = useStyles()
  const navigate = useNavigate()
  const zones = useZones()
  const teams = useTeams()
  const [params, setParams] = useSearchParams()
  const view = readApplicationView(params)

  const update = (change: Partial<ApplicationView>, replace = false) =>
    setParams(writeApplicationView({ ...view, page: 1, ...change }), { replace })
  // Replaces the address rather than adding a history entry per search.
  const [text, setText] = useSearchText(view.q, (q) => update({ q }, true))

  const request = { ...view, q: view.q.trim() || undefined, pageSize }
  const search = useQuery({
    queryKey: [...applicationsKey, 'search', request],
    queryFn: ({ signal }) => searchApplications(request, signal),
    placeholderData: keepPreviousData,
  })
  const filtered = Boolean(request.q || view.zone || view.environment || view.owner || view.needsReview !== undefined)

  return (
    <section>
      <PageHeader title="Applications">
        <Button appearance="primary" icon={<AddRegular />} onClick={() => navigate('/applications/new')}>
          New application
        </Button>
      </PageHeader>

      <SearchBox
        className={styles.search}
        size="large"
        aria-label="Search applications"
        placeholder="Search by name, owner, component, product or URL"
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
        <Field label="Review" className={styles.filter}>
          <Select
            value={view.needsReview === undefined ? '' : view.needsReview ? 'yes' : 'no'}
            onChange={(_, d) => update({ needsReview: d.value ? d.value === 'yes' : undefined })}
          >
            <option value="">Any</option>
            <option value="yes">Needs review</option>
            <option value="no">No review needed</option>
          </Select>
        </Field>
        {filtered && (
          <Button
            appearance="subtle"
            icon={<DismissRegular />}
            onClick={() => {
              setText('')
              update({ q: '', zone: undefined, environment: undefined, owner: undefined, needsReview: undefined })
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
        empty={filtered ? 'No applications match this search.' : 'No applications yet. Add one with New application.'}
      >
        {(result) => (
          <>
            <SearchCorrections corrections={result.corrections} />
            {result.items.length === 0 && <Text role="status">This page is past the end of the results.</Text>}
            <div className={styles.scroll}>
              <Table aria-label="Applications" size="small" sortable className={styles.table}>
                <TableHeader>
                  <TableRow>
                    <SortHeaderCell label="Name" field="Name" view={view} onSort={update} />
                    <SortHeaderCell label="Zone" field="Zone" view={view} onSort={update} />
                    <SortHeaderCell label="Owner" field="Owner" view={view} onSort={update} />
                    <TableHeaderCell>Components</TableHeaderCell>
                    <TableHeaderCell>Status</TableHeaderCell>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {result.items.map((row) => (
                    <TableRow key={row.id}>
                      <TableCell>
                        <AppLink to={`/applications/${row.id}`}>{row.name}</AppLink>
                      </TableCell>
                      <TableCell>{row.zoneName}</TableCell>
                      <TableCell>{row.owner?.name}</TableCell>
                      <TableCell>{row.componentCount}</TableCell>
                      <TableCell>
                        {row.needsReview && (
                          <Badge appearance="tint" color="warning">
                            Needs review
                          </Badge>
                        )}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </div>
            <Pager page={result.page} pageSize={result.pageSize} totalCount={result.totalCount} label="applications" onChange={(page) => update({ page })} />
          </>
        )}
      </DataState>
    </section>
  )
}
