import { Button, Field, Input, Table, TableBody, TableCell, TableHeader, TableHeaderCell, TableRow, Textarea } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import type { Zone, ZoneInput } from '../api/types'
import { createZone, deleteZone, setExternalDomain, updateZone } from '../api/zones'
import { refreshInventory, useZones, zonesKey } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { ConfirmDelete } from '../components/ConfirmDelete'
import { DataState } from '../components/DataState'
import { FormDialog } from '../components/FormDialog'
import { PageHeader } from '../components/PageHeader'
import { ReturnLink } from '../components/ReturnLink'
import { RowActions } from '../components/RowActions'
import { orNull } from '../lib/words'

type Form = ZoneInput & { externalDomain: string }
const blank: Form = { name: '', description: null, externalDomain: '' }

export function ZonesPage() {
  usePageTitle('Zones')
  const zones = useZones()
  const queryClient = useQueryClient()
  const [editing, setEditing] = useState<{ zone?: Zone; input: Form; detailsSaved?: boolean } | undefined>()
  const [deleting, setDeleting] = useState<Zone | undefined>()

  const refresh = () =>
    Promise.all([queryClient.invalidateQueries({ queryKey: zonesKey }), refreshInventory(queryClient)])
  const save = useMutation({
    mutationFn: async ({ zone, input }: { zone?: Zone; input: Form }) => {
      const externalDomain = orNull(input.externalDomain)
      const details = { name: input.name.trim(), description: orNull(input.description ?? '') }
      setEditing((current) => current && { ...current, detailsSaved: false })
      // The external domain has its own request. Send only what changed, and remember what is saved so far, so
      // trying again after a refused domain doesn't create the zone twice.
      let saved = zone
      if (!saved) saved = await createZone(details)
      else if (saved.name !== details.name || saved.description !== details.description) saved = await updateZone(saved.id, details)
      setEditing((current) => current && { ...current, zone: saved, detailsSaved: true })
      if (externalDomain !== saved.externalDomain) await setExternalDomain(saved.id, externalDomain)
    },
    onError: () => void refresh(),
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
    setEditing({ zone, input: zone ? { name: zone.name, description: zone.description, externalDomain: zone.externalDomain ?? '' } : blank })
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
                <TableHeaderCell>External domain</TableHeaderCell>
                <TableHeaderCell>Description</TableHeaderCell>
                <TableHeaderCell>Actions</TableHeaderCell>
              </TableRow>
            </TableHeader>
            <TableBody>
              {list.map((zone) => (
                <TableRow key={zone.id}>
                  <TableCell>{zone.name}</TableCell>
                  <TableCell>{zone.externalDomain}</TableCell>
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
        errorTitle={editing?.detailsSaved ? 'The zone is saved, but not its external domain' : undefined}
        onCancel={() => setEditing(undefined)}
        onSubmit={() => editing && save.mutate({ zone: editing.zone, input: editing.input })}
      >
        {editing && (
          <>
          <Field label="Name" required>
            <Input value={editing.input.name} onChange={(_, d) => setEditing({ ...editing, input: { ...editing.input, name: d.value } })} />
          </Field>
          <Field label="External domain" hint="Optional, such as eu.example.com. External URLs in this zone must then be on it. URLs already recorded are kept.">
            <Input
              value={editing.input.externalDomain}
              onChange={(_, d) => setEditing({ ...editing, input: { ...editing.input, externalDomain: d.value } })}
            />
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
