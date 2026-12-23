import { Button, Field, Input, makeStyles, MessageBar, MessageBarBody, MessageBarTitle, Text, Textarea, tokens } from '@fluentui/react-components'
import { ArrowLeftRegular, DeleteRegular } from '@fluentui/react-icons'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useLocation, useNavigate, useParams } from 'react-router'
import { ApiError } from '../api/client'
import type { VirtualMachine } from '../api/types'
import {
  changeOperatingSystem,
  deleteVirtualMachine,
  getVirtualMachineHistory,
  renameVirtualMachine,
  updateVmDetails,
} from '../api/virtualMachines'
import { refreshInventory, useOperatingSystems, vmImpactQuery, vmQuery, vmsKey } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { AppLink } from '../components/AppLink'
import { ConfirmDelete } from '../components/ConfirmDelete'
import { DataState } from '../components/DataState'
import { EditableSection } from '../components/EditableSection'
import { HistorySection } from '../components/HistorySection'
import { ImpactWarning, VmImpactList } from '../components/Impact'
import { PageHeader } from '../components/PageHeader'
import { QuerySelect } from '../components/QuerySelect'
import { Section } from '../components/Section'
import { afterDialogsClose } from '../lib/afterDialogsClose'
import { orNull } from '../lib/words'
import { EnvironmentSection } from './vm/EnvironmentSection'
import { SoftwareSection } from './vm/SoftwareSection'

const useStyles = makeStyles({
  grid: { display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(280px, 1fr))', gap: tokens.spacingHorizontalM, marginBottom: tokens.spacingVerticalM },
  stack: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalM },
  muted: { color: tokens.colorNeutralForeground3 },
  pre: { whiteSpace: 'pre-wrap' },
})

function Sections({ vm, onSaved }: { vm: VirtualMachine; onSaved: (vm: VirtualMachine) => Promise<void> }) {
  const styles = useStyles()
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
      <Section title="Zone">
        <Text>{vm.zone.name}</Text>
      </Section>
      <EnvironmentSection vm={vm} save={save} />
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
  const { queryKey: vmKey } = vmQuery(id)
  const query = useQuery(vmQuery(id))
  const impact = useQuery(vmImpactQuery(id))
  usePageTitle(query.data?.name ?? 'Virtual machine')
  const [deleting, setDeleting] = useState(false)

  const saved = async (vm: VirtualMachine) => {
    queryClient.setQueryData(vmKey, vm)
    await refreshInventory(queryClient, vmKey)
  }

  const remove = useMutation({
    mutationFn: () => deleteVirtualMachine(id),
    onSuccess: () => {
      setDeleting(false)
      afterDialogsClose(() => {
        navigate('/virtual-machines', { replace: true })
        queryClient.removeQueries({ queryKey: vmKey })
        void refreshInventory(queryClient)
      })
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
                  void impact.refetch()
                  setDeleting(true)
                }}
              >
                Delete VM
              </Button>
            </PageHeader>
            <Sections vm={vm} onSaved={saved} />
            <div className={styles.stack}>
              <Section title="Applications">
                <DataState query={impact} loadingLabel="Loading applications…" isEmpty={(i) => i.placed.length === 0} empty="No applications are recorded on this VM.">
                  {(i) => <VmImpactList impact={i} links intro={`If this ${i.environment} VM fails, these applications are affected:`} />}
                </DataState>
              </Section>
              <SoftwareSection vm={vm} onChanged={saved} />
              <HistorySection queryKey={[...vmsKey, 'history', vm.id]} load={(page, signal) => getVirtualMachineHistory(vm.id, page, signal)} />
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
              >
                <ImpactWarning query={impact}>
                  {(i) =>
                    i.placed.length > 0 && <VmImpactList impact={i} intro="These applications lose this VM and will be marked as needing review:" />
                  }
                </ImpactWarning>
              </ConfirmDelete>
          </>
        )}
      </DataState>
    </section>
  )
}
