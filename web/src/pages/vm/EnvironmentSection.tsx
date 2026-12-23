import { Field, Select, Text } from '@fluentui/react-components'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { environments, type DeploymentEnvironment, type VirtualMachine } from '../../api/types'
import { changeEnvironment } from '../../api/virtualMachines'
import { vmImpactQuery } from '../../app/queries'
import { ConfirmDelete } from '../../components/ConfirmDelete'
import { EditableSection } from '../../components/EditableSection'
import { ImpactWarning, VmImpactList } from '../../components/Impact'

type Question = { environment: DeploymentEnvironment; answer: (goAhead: boolean) => void }

/** The VM's environment. Changing it asks first when applications run on the VM, because each will need a review. */
export function EnvironmentSection({ vm, save }: { vm: VirtualMachine; save: (request: Promise<VirtualMachine>) => Promise<void> }) {
  const queryClient = useQueryClient()
  const impact = useQuery(vmImpactQuery(vm.id))
  const [question, setQuestion] = useState<Question | undefined>()

  const mayAffectApplications = async () => {
    try {
      return (await queryClient.fetchQuery({ ...vmImpactQuery(vm.id), staleTime: 0 })).placed.length > 0
    } catch {
      return true // Unknown, so ask; the warning says the list could not be loaded.
    }
  }

  const change = async (environment: DeploymentEnvironment) => {
    if (environment === vm.environment) return
    if (await mayAffectApplications()) {
      const goAhead = await new Promise<boolean>((answer) => setQuestion({ environment, answer }))
      setQuestion(undefined)
      if (!goAhead) return
    }
    await save(changeEnvironment(vm.id, environment))
  }

  return (
    <>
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
        save={change}
      />
      <ConfirmDelete
        open={question !== undefined}
        title={`Move ${vm.name} to ${question?.environment ?? vm.environment}?`}
        itemLabel={vm.name}
        actionLabel="Change environment"
        description={`It is in ${vm.environment} now.`}
        deleting={false}
        error={undefined}
        onConfirm={() => question?.answer(true)}
        onCancel={() => question?.answer(false)}
      >
        <ImpactWarning query={impact}>
          {(i) =>
            i.placed.length > 0 ? (
              <VmImpactList impact={i} intro="These applications stay on the VM and will be marked as needing review:" />
            ) : (
              <Text>No applications run on it.</Text>
            )
          }
        </ImpactWarning>
      </ConfirmDelete>
    </>
  )
}
