import { Button, Field, Input, Table, TableBody, TableCell, TableHeader, TableHeaderCell, TableRow, Textarea } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { createTeam, deleteTeam, updateTeam } from '../api/teams'
import type { Team } from '../api/types'
import { refreshInventory, teamsKey, useTeams } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { ConfirmDelete } from '../components/ConfirmDelete'
import { DataState } from '../components/DataState'
import { FormDialog } from '../components/FormDialog'
import { PageHeader } from '../components/PageHeader'
import { RowActions } from '../components/RowActions'
import { orNull } from '../lib/words'

type Editing = { team?: Team; name: string; description: string }

export function TeamsPage() {
  usePageTitle('Teams')
  const teams = useTeams()
  const queryClient = useQueryClient()
  const [editing, setEditing] = useState<Editing | undefined>()
  const [deleting, setDeleting] = useState<Team | undefined>()

  // VM and application pages show these names too.
  const refresh = () => Promise.all([queryClient.invalidateQueries({ queryKey: teamsKey }), refreshInventory(queryClient)])
  const save = useMutation({
    mutationFn: ({ team, name, description }: Editing) => {
      const input = { name: name.trim(), description: orNull(description) }
      return team ? updateTeam(team.id, input) : createTeam(input)
    },
    onSuccess: async () => {
      await refresh()
      setEditing(undefined)
    },
  })
  const remove = useMutation({
    mutationFn: (team: Team) => deleteTeam(team.id),
    onSuccess: async () => {
      await refresh()
      setDeleting(undefined)
    },
  })

  const open = (team?: Team) => {
    save.reset()
    setEditing({ team, name: team?.name ?? '', description: team?.description ?? '' })
  }

  return (
    <section>
      <PageHeader title="Teams">
        <Button appearance="primary" icon={<AddRegular />} onClick={() => open()}>
          New team
        </Button>
      </PageHeader>
      <DataState query={teams} loadingLabel="Loading teams…" isEmpty={(t) => t.length === 0} empty="No teams yet. Add the first one with New team.">
        {(list) => (
          <Table aria-label="Teams" size="small">
            <TableHeader>
              <TableRow>
                <TableHeaderCell>Name</TableHeaderCell>
                <TableHeaderCell>Description</TableHeaderCell>
                <TableHeaderCell>Actions</TableHeaderCell>
              </TableRow>
            </TableHeader>
            <TableBody>
              {list.map((team) => (
                <TableRow key={team.id}>
                  <TableCell>{team.name}</TableCell>
                  <TableCell>{team.description}</TableCell>
                  <TableCell>
                    <RowActions
                      label={team.name}
                      onEdit={() => open(team)}
                      onDelete={() => {
                        remove.reset()
                        setDeleting(team)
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
        title={editing?.team ? 'Edit team' : 'New team'}
        submitting={save.isPending}
        error={save.error}
        onCancel={() => setEditing(undefined)}
        onSubmit={() => editing && save.mutate(editing)}
      >
        {editing && (
          <>
            <Field label="Name" required hint="Unique. A new name shows on everything the team owns.">
              <Input value={editing.name} onChange={(_, d) => setEditing({ ...editing, name: d.value })} />
            </Field>
            <Field label="Description">
              <Textarea value={editing.description} onChange={(_, d) => setEditing({ ...editing, description: d.value })} />
            </Field>
          </>
        )}
      </FormDialog>

      <ConfirmDelete
        open={deleting !== undefined}
        itemLabel={deleting?.name ?? ''}
        inUse={deleting && { owner: deleting.id }}
        deleting={remove.isPending}
        error={remove.error}
        onConfirm={() => deleting && remove.mutate(deleting)}
        onCancel={() => setDeleting(undefined)}
      />
    </section>
  )
}
