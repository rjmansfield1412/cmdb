import { Button, Field, Input, Select, Table, TableBody, TableCell, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { createOperatingSystem, deleteOperatingSystem, updateOperatingSystem } from '../api/operatingSystems'
import { osFamilies, type OsEntry, type OsEntryInput, type OsFamily } from '../api/types'
import { operatingSystemsKey, vmsKey, useOperatingSystems, useOperatingSystemUsage } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { ConfirmDelete } from '../components/ConfirmDelete'
import { DataState } from '../components/DataState'
import { FormDialog } from '../components/FormDialog'
import { PageHeader } from '../components/PageHeader'
import { ReturnLink } from '../components/ReturnLink'
import { RowActions } from '../components/RowActions'
import { UsageWarning } from '../components/UsageWarning'
import { needsYes } from '../lib/usage'

/** `yes` agrees to change what everything using the release shows; `checked` is set once Save has been tried. */
type Editing = { os?: OsEntry; input: OsEntryInput; yes: boolean; checked: boolean }

const blank: OsEntryInput = { family: 'Linux', vendor: '', name: '', edition: null, majorVersion: '', minorVersion: null, eolDate: null }

const version = (os: OsEntry) => (os.minorVersion ? `${os.majorVersion}.${os.minorVersion}` : os.majorVersion)

const toInput = (os: OsEntry): OsEntryInput => ({
  family: os.family,
  vendor: os.vendor,
  name: os.name,
  edition: os.edition,
  majorVersion: os.majorVersion,
  minorVersion: os.minorVersion,
  eolDate: os.eolDate,
})

export function OperatingSystemsPage() {
  usePageTitle('Operating systems')
  const list = useOperatingSystems()
  const queryClient = useQueryClient()
  const [editing, setEditing] = useState<Editing | undefined>()
  const [deleting, setDeleting] = useState<OsEntry | undefined>()

  // VM rows and pages show these names too.
  const refresh = () =>
    Promise.all([queryClient.invalidateQueries({ queryKey: operatingSystemsKey }), queryClient.invalidateQueries({ queryKey: vmsKey })])
  const save = useMutation({
    mutationFn: ({ os, input }: { os?: OsEntry; input: OsEntryInput }) => (os ? updateOperatingSystem(os.id, input) : createOperatingSystem(input)),
    onSuccess: async () => {
      await refresh()
      setEditing(undefined)
    },
  })
  const remove = useMutation({
    mutationFn: (os: OsEntry) => deleteOperatingSystem(os.id),
    onSuccess: async () => {
      await refresh()
      setDeleting(undefined)
    },
  })

  const open = (os?: OsEntry) => {
    save.reset()
    setEditing({ os, input: os ? toInput(os) : blank, yes: false, checked: false })
  }
  const usage = useOperatingSystemUsage(editing?.os?.id)
  const shownChanges =
    editing?.os !== undefined &&
    (['name', 'edition', 'majorVersion', 'minorVersion'] as const).some((key) => (editing.input[key] ?? '').trim() !== (editing.os?.[key] ?? ''))
  const set = (change: Partial<OsEntryInput>) => editing && setEditing({ ...editing, input: { ...editing.input, ...change } })
  const text = (key: 'vendor' | 'name' | 'majorVersion', label: string) =>
    editing && (
      <Field label={label} required>
        <Input value={editing.input[key]} onChange={(_, d) => set({ [key]: d.value })} />
      </Field>
    )
  const optional = (key: 'edition' | 'minorVersion', label: string) =>
    editing && (
      <Field label={label}>
        <Input value={editing.input[key] ?? ''} onChange={(_, d) => set({ [key]: d.value || null })} />
      </Field>
    )

  return (
    <section>
      <PageHeader title="Operating systems">
        <Button appearance="primary" icon={<AddRegular />} onClick={() => open()}>
          New operating system
        </Button>
      </PageHeader>
      <ReturnLink />
      <DataState
        query={list}
        loadingLabel="Loading operating systems…"
        isEmpty={(l) => l.length === 0}
        empty="No operating systems yet. Add the first one with New operating system."
      >
        {(entries) => (
          <Table aria-label="Operating systems" size="small">
            <TableHeader>
              <TableRow>
                <TableHeaderCell>Family</TableHeaderCell>
                <TableHeaderCell>Vendor</TableHeaderCell>
                <TableHeaderCell>Name</TableHeaderCell>
                <TableHeaderCell>Version</TableHeaderCell>
                <TableHeaderCell>End of life</TableHeaderCell>
                <TableHeaderCell>Edition</TableHeaderCell>
                <TableHeaderCell>Actions</TableHeaderCell>
              </TableRow>
            </TableHeader>
            <TableBody>
              {entries.map((os) => (
                <TableRow key={os.id}>
                  <TableCell>{os.family}</TableCell>
                  <TableCell>{os.vendor}</TableCell>
                  <TableCell>{os.name}</TableCell>
                  <TableCell>{version(os)}</TableCell>
                  <TableCell>{os.eolDate}</TableCell>
                  <TableCell>{os.edition}</TableCell>
                  <TableCell>
                    <RowActions
                      label={os.displayName}
                      onEdit={() => open(os)}
                      onDelete={() => {
                        remove.reset()
                        setDeleting(os)
                      }}
                    />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </DataState>

      <FormDialog
        open={editing !== undefined}
        title={editing?.os ? 'Edit operating system' : 'New operating system'}
        submitting={save.isPending}
        error={save.error}
        onCancel={() => setEditing(undefined)}
        onSubmit={() => {
          if (!editing) return
          setEditing({ ...editing, checked: true })
          if (editing.yes || !needsYes(usage, shownChanges)) save.mutate({ os: editing.os, input: editing.input })
        }}
      >
        {editing && (
          <>
          <Field label="Family" required>
            <Select value={editing.input.family} onChange={(_, d) => set({ family: d.value as OsFamily })}>
              {osFamilies.map((f) => (
                <option key={f} value={f}>
                  {f}
                </option>
              ))}
            </Select>
          </Field>
          {text('vendor', 'Vendor')}
          {text('name', 'Name')}
          {optional('edition', 'Edition')}
          {text('majorVersion', 'Major version')}
          {optional('minorVersion', 'Minor version')}
          <Field label="End of life">
            <Input type="date" value={editing.input.eolDate ?? ''} onChange={(_, d) => set({ eolDate: d.value || null })} />
          </Field>
          {editing.os && (
            <UsageWarning
              usage={usage}
              shownChanges={shownChanges}
              advice="To record an upgrade, change the operating system on the VM's own page instead."
              yes={editing.yes}
              onYes={(yes) => setEditing({ ...editing, yes })}
              checked={editing.checked}
            />
          )}
          </>
        )}
      </FormDialog>

      <ConfirmDelete
          open={deleting !== undefined}
          itemLabel={deleting?.displayName ?? ''}
          inUse={deleting && { os: deleting.id }}
          deleting={remove.isPending}
          error={remove.error}
          onConfirm={() => deleting && remove.mutate(deleting)}
          onCancel={() => setDeleting(undefined)}
        />
    </section>
  )
}
