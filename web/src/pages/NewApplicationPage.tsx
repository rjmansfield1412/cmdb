import { Button, Field, Input, makeStyles, Textarea, tokens } from '@fluentui/react-components'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { createApplication } from '../api/applications'
import { refreshInventory, teamsKey, useTeams, useZones } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { AppLink } from '../components/AppLink'
import { ErrorMessage } from '../components/DataState'
import { PageHeader } from '../components/PageHeader'
import { QuerySelect } from '../components/QuerySelect'
import { TeamPicker } from '../components/TeamPicker'
import { clearDraft, loadDraft, saveDraft } from '../lib/draft'
import { ownerIdOf } from '../lib/owner'
import { nothingPicked, type Picked } from '../lib/picked'
import { orNull } from '../lib/words'

// Raise the number when the draft's shape changes, so one kept from before isn't read.
const draftKey = 'cmdb.newApplication.2'
const here = encodeURIComponent('/applications/new')

type Draft = { name: string; zoneId: string; owner: Picked; description: string }
const blank: Draft = { name: '', zoneId: '', owner: nothingPicked, description: '' }

const useStyles = makeStyles({
  form: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalM, maxWidth: '560px' },
  actions: { display: 'flex', gap: tokens.spacingHorizontalS },
})

export function NewApplicationPage() {
  usePageTitle('New application')
  const styles = useStyles()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const zones = useZones()
  const teams = useTeams()
  const [draft, setDraft] = useState<Draft>(() => loadDraft(draftKey, blank))
  const [checked, setChecked] = useState(false)

  const set = (change: Partial<Draft>) => {
    const next = { ...draft, ...change }
    setDraft(next)
    saveDraft(draftKey, next)
  }

  const ownerId = ownerIdOf(draft.owner, teams.data)
  const create = useMutation({
    mutationFn: () => createApplication({ name: draft.name.trim(), zoneId: draft.zoneId, ownerId: ownerId ?? null, description: orNull(draft.description) }),
    // The team may have been deleted since it was chosen.
    onError: () => void queryClient.invalidateQueries({ queryKey: teamsKey }),
    onSuccess: async (application) => {
      clearDraft(draftKey)
      await refreshInventory(queryClient)
      navigate(`/applications/${application.id}`)
    },
  })

  const missing = {
    name: !draft.name.trim() ? 'Enter a name.' : undefined,
    zone: !draft.zoneId ? 'Choose a zone.' : undefined,
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (create.isPending) return
    setChecked(true)
    if (missing.name || missing.zone || ownerId === undefined) return
    create.mutate()
  }

  return (
    <section>
      <PageHeader title="New application" />
      <form className={styles.form} onSubmit={submit} noValidate>
        <Field label="Name" required validationMessage={checked ? missing.name : undefined} hint="Unique within its zone. The same application can exist in every zone.">
          <Input value={draft.name} onChange={(_, d) => set({ name: d.value })} />
        </Field>
        <QuerySelect
          label="Zone"
          required
          query={zones}
          value={draft.zoneId}
          emptyOption="Choose a zone"
          option={(z) => ({ value: z.id, label: z.name })}
          onChange={(zoneId) => set({ zoneId })}
          validationMessage={checked ? missing.zone : undefined}
          hint={
            <>
              It can't be changed later. <AppLink inline to={`/zones?returnTo=${here}`}>Add a zone</AppLink>
            </>
          }
        />
        <TeamPicker value={draft.owner} checked={checked} onChange={(owner) => set({ owner })} />
        <Field label="Description">
          <Textarea value={draft.description} onChange={(_, d) => set({ description: d.value })} />
        </Field>
        {create.isError && <ErrorMessage error={create.error} title="Not created" />}
        <div className={styles.actions}>
          <Button type="submit" appearance="primary" disabledFocusable={create.isPending}>
            {create.isPending ? 'Creating…' : 'Create application'}
          </Button>
          <Button
            type="button"
            onClick={() => {
              clearDraft(draftKey)
              navigate('/applications')
            }}
          >
            Cancel
          </Button>
        </div>
      </form>
    </section>
  )
}
