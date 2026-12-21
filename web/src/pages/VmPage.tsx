import { Button, Field, Input, makeStyles, MessageBar, MessageBarBody, MessageBarTitle, Select, Text, Textarea, tokens } from '@fluentui/react-components'
import { ArrowLeftRegular, DeleteRegular } from '@fluentui/react-icons'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useLocation, useNavigate, useParams } from 'react-router'
import { ApiError } from '../api/client'
import { environments, type DeploymentEnvironment, type VirtualMachine } from '../api/types'
import {
  changeEnvironment,
  changeOperatingSystem,
  deleteVirtualMachine,
  getVirtualMachine,
  moveVirtualMachine,
  renameVirtualMachine,
  updateVmDetails,
} from '../api/virtualMachines'
import { auditKey, useOperatingSystems, useZones, vmsKey } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { ConfirmDelete } from '../components/ConfirmDelete'
import { DataState } from '../components/DataState'
import { EditableSection } from '../components/EditableSection'
import { PageHeader } from '../components/PageHeader'
import { QuerySelect } from '../components/QuerySelect'
import { HistorySection } from './vm/HistorySection'
import { SoftwareSection } from './vm/SoftwareSection'
import { AppLink } from '../components/AppLink'

const useStyles = makeStyles({
  grid: { display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(280px, 1fr))', gap: tokens.spacingHorizontalM, marginBottom: tokens.spacingVerticalM },
  stack: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalM },
  muted: { color: tokens.colorNeutralForeground3 },
  pre: { whiteSpace: 'pre-wrap' },
})

const orNull = (value: string) => (value.trim() ? value.trim() : null)

function Sections({ vm, onSaved }: { vm: VirtualMachine; onSaved: (vm: VirtualMachine) => Promise<void> }) {
  const styles = useStyles()
  const zones = useZones()
  const operatingSystems = useOperatingSystems()
  const save = async (request: Promise<VirtualMachine>) => onSaved(await request)

  return (
    <div className={styles.grid}>
      <EditableSection
        title="Name"
        view={<Text>{vm.name}</Text>}
        start={() => vm.name}
        form={(name, setName) => (
          <Field label="Machine name" required>
            <Input value={name} onChange={(_, d) => setName(d.value)} />
          </Field>
        )}
        save={(name) => save(renameVirtualMachine(vm.id, name.trim()))}
      />
      <EditableSection
        title="Zone"
        view={<Text>{vm.zone.name}</Text>}
        start={() => vm.zone.id}
        form={(zoneId, setZoneId) => (
          <QuerySelect
            label="Zone"
            required
            query={zones}
            value={zoneId}
            option={(z) => ({ value: z.id, label: z.name })}
            fallback={[{ value: vm.zone.id, label: vm.zone.name }]}
            onChange={setZoneId}
          />
        )}
        save={(zoneId) => save(moveVirtualMachine(vm.id, zoneId))}
      />
      <EditableSection
        title="Environment"
        view={<Text>{vm.environment}</Text>}
        start={() => vm.environment}
        form={(environment, setEnvironment) => (
          <Field label="Environment" required>
            <Select value={environment} onChange={(_, d) => setEnvironment(d.value as DeploymentEnvironment)}>
              {environments.map((e) => (
                <option key={e} value={e}>
                  {e}
                </option>
              ))}
            </Select>
          </Field>
        )}
        save={(environment) => save(changeEnvironment(vm.id, environment))}
      />
      <EditableSection
        title="Operating system"
        view={
          <Text>
            {vm.operatingSystem.displayName}
            {vm.operatingSystem.build ? <span className={styles.muted}> (build {vm.operatingSystem.build})</span> : null}
          </Text>
        }
        start={() => ({ osId: vm.operatingSystem.id, build: vm.operatingSystem.build ?? '' })}
        form={(value, setValue) => (
          <>
            <QuerySelect
              label="Operating system"
              required
              query={operatingSystems}
              value={value.osId}
              option={(o) => ({ value: o.id, label: o.displayName })}
              fallback={[{ value: vm.operatingSystem.id, label: vm.operatingSystem.displayName }]}
              onChange={(osId) => setValue({ ...value, osId })}
            />
            <Field label="Build">
              <Input value={value.build} onChange={(_, d) => setValue({ ...value, build: d.value })} />
            </Field>
          </>
        )}
        save={(value) => save(changeOperatingSystem(vm.id, value.osId, orNull(value.build)))}
      />
      <EditableSection
        title="Owner and description"
        view={
          <div className={styles.stack}>
            <Text>{vm.owner ?? <span className={styles.muted}>No owner</span>}</Text>
            {vm.description && <Text className={styles.pre}>{vm.description}</Text>}
          </div>
        }
        start={() => ({ owner: vm.owner ?? '', description: vm.description ?? '' })}
        form={(value, setValue) => (
          <>
            <Field label="Owner">
              <Input value={value.owner} onChange={(_, d) => setValue({ ...value, owner: d.value })} />
            </Field>
            <Field label="Description">
              <Textarea value={value.description} onChange={(_, d) => setValue({ ...value, description: d.value })} />
            </Field>
          </>
        )}
        save={(value) => save(updateVmDetails(vm.id, orNull(value.owner), orNull(value.description)))}
      />
    </div>
  )
}

function Gone() {
  return (
    <MessageBar intent="warning">
      <MessageBarBody>
        <MessageBarTitle>This virtual machine no longer exists</MessageBarTitle>
        It may have been deleted. The{' '}
        <AppLink inline to="/audit?itemType=VirtualMachine">audit log</AppLink>{' '}
        still shows its changes.
      </MessageBarBody>
    </MessageBar>
  )
}

export function VmPage() {
  const { id = '' } = useParams()
  const styles = useStyles()
  const navigate = useNavigate()
  const location = useLocation()
  const queryClient = useQueryClient()
  const vmKey = [...vmsKey, 'vm', id]
  const query = useQuery({ queryKey: vmKey, queryFn: ({ signal }) => getVirtualMachine(id, signal) })
  usePageTitle(query.data?.name ?? 'Virtual machine')
  const [deleting, setDeleting] = useState(false)

  const saved = async (vm: VirtualMachine) => {
    queryClient.setQueryData(vmKey, vm)
    // Search results, counts and history all change with the VM; refetch everything else about VMs.
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: vmsKey, predicate: (q) => q.queryKey[2] !== id || q.queryKey[1] !== 'vm' }),
      queryClient.invalidateQueries({ queryKey: auditKey }),
    ])
  }

  const remove = useMutation({
    mutationFn: () => deleteVirtualMachine(id),
    onSuccess: async () => {
      queryClient.removeQueries({ queryKey: vmKey })
      await queryClient.invalidateQueries({ queryKey: vmsKey })
      navigate('/virtual-machines', { replace: true })
    },
  })

  // The first page in this tab has the "default" key: there is nothing to go back to, so go to the list.
  const back = () => (location.key === 'default' ? navigate('/virtual-machines') : navigate(-1))

  if (query.error instanceof ApiError && query.error.isNotFound) {
    return (
      <section>
        <PageHeader title="Virtual machine" />
        <Gone />
      </section>
    )
  }

  return (
    <section>
      <Button appearance="subtle" icon={<ArrowLeftRegular />} onClick={back}>
        Back
      </Button>
      <DataState query={query} loadingLabel="Loading virtual machine…">
        {(vm) => (
          <>
            <PageHeader title={vm.name}>
              <Button
                icon={<DeleteRegular />}
                onClick={() => {
                  remove.reset()
                  setDeleting(true)
                }}
              >
                Delete VM
              </Button>
            </PageHeader>
            <Sections vm={vm} onSaved={saved} />
            <div className={styles.stack}>
              <SoftwareSection vm={vm} onChanged={saved} />
              <HistorySection vmId={vm.id} />
            </div>
            <ConfirmDelete
                open={deleting}
                itemLabel={vm.name}
                typeToConfirm={vm.name}
                description={`This permanently deletes ${vm.name} and its software inventory. The audit log keeps its name, who deleted it and when.`}
                deleting={remove.isPending}
                error={remove.error}
                onConfirm={() => remove.mutate()}
                onCancel={() => setDeleting(false)}
              />
          </>
        )}
      </DataState>
    </section>
  )
}
