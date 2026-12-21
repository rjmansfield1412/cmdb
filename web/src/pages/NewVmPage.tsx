import { Button, Field, Input, makeStyles, Select, Textarea, tokens } from '@fluentui/react-components'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { environments, type DeploymentEnvironment } from '../api/types'
import { registerVirtualMachine } from '../api/virtualMachines'
import { useOperatingSystems, useZones, vmsKey } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { ErrorMessage } from '../components/DataState'
import { PageHeader } from '../components/PageHeader'
import { QuerySelect } from '../components/QuerySelect'
import { clearDraft, loadDraft, saveDraft } from '../lib/draft'
import { AppLink } from '../components/AppLink'

const draftKey = 'cmdb.newVm'
const here = encodeURIComponent('/virtual-machines/new')

type Draft = {
  name: string
  zoneId: string
  environment: DeploymentEnvironment
  operatingSystemId: string
  build: string
  owner: string
  description: string
}

const blank: Draft = { name: '', zoneId: '', environment: 'Production', operatingSystemId: '', build: '', owner: '', description: '' }

const useStyles = makeStyles({
  form: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalM, maxWidth: '560px' },
  actions: { display: 'flex', gap: tokens.spacingHorizontalS },
})

const orNull = (value: string) => (value.trim() ? value.trim() : null)

export function NewVmPage() {
  usePageTitle('New virtual machine')
  const styles = useStyles()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const zones = useZones()
  const operatingSystems = useOperatingSystems()
  const [draft, setDraft] = useState<Draft>(() => loadDraft(draftKey, blank))
  const [checked, setChecked] = useState(false)

  const set = (change: Partial<Draft>) => {
    const next = { ...draft, ...change }
    setDraft(next)
    saveDraft(draftKey, next)
  }

  const register = useMutation({
    mutationFn: () =>
      registerVirtualMachine({
        name: draft.name.trim(),
        zoneId: draft.zoneId,
        environment: draft.environment,
        operatingSystemId: draft.operatingSystemId,
        operatingSystemBuild: orNull(draft.build),
        owner: orNull(draft.owner),
        description: orNull(draft.description),
      }),
    onSuccess: async (vm) => {
      clearDraft(draftKey)
      await queryClient.invalidateQueries({ queryKey: vmsKey })
      navigate(`/virtual-machines/${vm.id}`)
    },
  })

  const missing = {
    name: !draft.name.trim() ? 'Enter a machine name.' : undefined,
    zone: !draft.zoneId ? 'Choose a zone.' : undefined,
    os: !draft.operatingSystemId ? 'Choose an operating system.' : undefined,
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    setChecked(true)
    if (missing.name || missing.zone || missing.os) return
    register.mutate()
  }

  return (
    <section>
      <PageHeader title="New virtual machine" />
      <form className={styles.form} onSubmit={submit} noValidate>
        <Field label="Machine name" required validationMessage={checked ? missing.name : undefined} hint="The hostname, unique everywhere, at most 63 characters.">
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
          hint={<AppLink inline to={`/zones?returnTo=${here}`}>Add a zone</AppLink>}
        />
        <Field label="Environment" required>
          <Select value={draft.environment} onChange={(_, d) => set({ environment: d.value as DeploymentEnvironment })}>
            {environments.map((e) => (
              <option key={e} value={e}>
                {e}
              </option>
            ))}
          </Select>
        </Field>
        <QuerySelect
          label="Operating system"
          required
          query={operatingSystems}
          value={draft.operatingSystemId}
          emptyOption="Choose an operating system"
          option={(o) => ({ value: o.id, label: o.displayName })}
          onChange={(operatingSystemId) => set({ operatingSystemId })}
          validationMessage={checked ? missing.os : undefined}
          hint={<AppLink inline to={`/operating-systems?returnTo=${here}`}>Add an operating system</AppLink>}
        />
        <Field label="Build" hint="The VM's own OS build or kernel version, such as 20348.2849 or 5.14.0-427.el9.">
          <Input value={draft.build} onChange={(_, d) => set({ build: d.value })} />
        </Field>
        <Field label="Owner">
          <Input value={draft.owner} onChange={(_, d) => set({ owner: d.value })} />
        </Field>
        <Field label="Description">
          <Textarea value={draft.description} onChange={(_, d) => set({ description: d.value })} />
        </Field>
        {register.isError && <ErrorMessage error={register.error} title="Not registered" />}
        <div className={styles.actions}>
          <Button type="submit" appearance="primary" disabledFocusable={register.isPending}>
            {register.isPending ? 'Registering…' : 'Register VM'}
          </Button>
          <Button
            type="button"
            onClick={() => {
              clearDraft(draftKey)
              navigate('/virtual-machines')
            }}
          >
            Cancel
          </Button>
        </div>
      </form>
    </section>
  )
}
