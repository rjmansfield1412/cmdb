import { Button, Field, Input, Table, TableBody, TableCell, TableHeader, TableHeaderCell, TableRow, Textarea } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import type { Zone, ZoneInput } from '../api/types'
import { createZone, deleteZone, updateZone } from '../api/zones'
import { useZones, zonesKey, vmsKey } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { ConfirmDelete } from '../components/ConfirmDelete'
import { DataState } from '../components/DataState'
import { FormDialog } from '../components/FormDialog'
import { PageHeader } from '../components/PageHeader'
import { ReturnLink } from '../components/ReturnLink'
import { RowActions } from '../components/RowActions'

const blank: ZoneInput = { name: '', description: null }

export function ZonesPage() {
  usePageTitle('Zones')
  const zones = useZones()
  const queryClient = useQueryClient()
  const [editing, setEditing] = useState<{ zone?: Zone; input: ZoneInput } | undefined>()
  const [deleting, setDeleting] = useState<Zone | undefined>()

  // VM rows and pages show these names too.
  const refresh = () =>
    Promise.all([queryClient.invalidateQueries({ queryKey: zonesKey }), queryClient.invalidateQueries({ queryKey: vmsKey })])
  const save = useMutation({
    mutationFn: ({ zone, input }: { zone?: Zone; input: ZoneInput }) => (zone ? updateZone(zone.id, input) : createZone(input)),
    onSuccess: async () => {
      await refresh()
      setEditing(undefined)
    },
  })
  const remove = useMutation({
    mutationFn: (zone: Zone) => deleteZone(zone.id),
    onSuccess: async () => {
      await refresh()
      setDeleting(undefined)
    },
  })

  const open = (zone?: Zone) => {
    save.reset()
    setEditing({ zone, input: zone ? { name: zone.name, description: zone.description } : blank })
  }

  return (
    <section>
      <PageHeader title="Zones">
        <Button appearance="primary" icon={<AddRegular />} onClick={() => open()}>
          New zone
        </Button>
      </PageHeader>
      <ReturnLink />
      <DataState query={zones} loadingLabel="Loading zones…" isEmpty={(z) => z.length === 0} empty="No zones yet. Add the first one with New zone.">
        {(list) => (
          <Table aria-label="Zones" size="small">
            <TableHeader>
              <TableRow>
                <TableHeaderCell>Name</TableHeaderCell>
                <TableHeaderCell>Description</TableHeaderCell>
                <TableHeaderCell>Actions</TableHeaderCell>
              </TableRow>
            </TableHeader>
            <TableBody>
              {list.map((zone) => (
                <TableRow key={zone.id}>
                  <TableCell>{zone.name}</TableCell>
                  <TableCell>{zone.description}</TableCell>
                  <TableCell>
                    <RowActions
                      label={zone.name}
                      onEdit={() => open(zone)}
                      onDelete={() => {
                        remove.reset()
                        setDeleting(zone)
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
        title={editing?.zone ? 'Edit zone' : 'New zone'}
        submitting={save.isPending}
        error={save.error}
        onCancel={() => setEditing(undefined)}
        onSubmit={() => editing && save.mutate({ zone: editing.zone, input: editing.input })}
      >
        {editing && (
          <>
          <Field label="Name" required>
            <Input value={editing.input.name} onChange={(_, d) => setEditing({ ...editing, input: { ...editing.input, name: d.value } })} />
          </Field>
          <Field label="Description">
            <Textarea
              value={editing.input.description ?? ''}
              onChange={(_, d) => setEditing({ ...editing, input: { ...editing.input, description: d.value || null } })}
            />
          </Field>
          </>
        )}
      </FormDialog>

      <ConfirmDelete
          open={deleting !== undefined}
          itemLabel={deleting?.name ?? ''}
          inUse={deleting && { zone: deleting.id }}
          deleting={remove.isPending}
          error={remove.error}
          onConfirm={() => deleting && remove.mutate(deleting)}
          onCancel={() => setDeleting(undefined)}
        />
    </section>
  )
}
