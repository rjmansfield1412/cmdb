import { Button, makeStyles, Text, tokens } from '@fluentui/react-components'
import { AddRegular, DeleteRegular } from '@fluentui/react-icons'
import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { addDependency, removeDependency } from '../../api/applications'
import type { Application, ApplicationReference } from '../../api/types'
import { AppLink } from '../../components/AppLink'
import { ConfirmDelete } from '../../components/ConfirmDelete'
import { FormDialog } from '../../components/FormDialog'
import { ApplicationPicker } from '../../components/SearchPicker'
import { Section } from '../../components/Section'
import { nothingPicked, type Picked } from '../../lib/picked'

const useStyles = makeStyles({
  list: { listStyle: 'none', margin: 0, padding: 0 },
  row: { display: 'flex', alignItems: 'center', gap: tokens.spacingHorizontalS, minHeight: '28px' },
})

/** The applications this one needs, and those that need it. */
export function DependenciesSection({ application, onSaved }: { application: Application; onSaved: (application: Application) => Promise<void> }) {
  const styles = useStyles()
  const [adding, setAdding] = useState<Picked | undefined>()
  const [checked, setChecked] = useState(false)
  const [removing, setRemoving] = useState<ApplicationReference | undefined>()

  const add = useMutation({
    mutationFn: (otherId: string) => addDependency(application.id, otherId),
    onSuccess: async (saved) => {
      await onSaved(saved)
      setAdding(undefined)
    },
  })
  const remove = useMutation({
    mutationFn: (other: ApplicationReference) => removeDependency(application.id, other.id),
    onSuccess: async (saved) => {
      await onSaved(saved)
      setRemoving(undefined)
    },
  })

  return (
    <>
      <Section
        title="Depends on"
        action={
          <Button
            size="small"
            icon={<AddRegular />}
            onClick={() => {
              add.reset()
              setChecked(false)
              setAdding(nothingPicked)
            }}
          >
            Add dependency
          </Button>
        }
      >
        {application.dependsOn.length === 0 ? (
          <Text>It depends on no other application.</Text>
        ) : (
          <ul className={styles.list}>
            {application.dependsOn.map((a) => (
              <li key={a.id} className={styles.row}>
                <AppLink to={`/applications/${a.id}`}>{a.name}</AppLink>
                <Button
                  size="small"
                  appearance="subtle"
                  icon={<DeleteRegular />}
                  aria-label={`Remove ${a.name}`}
                  onClick={() => {
                    remove.reset()
                    setRemoving(a)
                  }}
                />
              </li>
            ))}
          </ul>
        )}
      </Section>
      <Section title="Used by">
        {application.usedBy.length === 0 ? (
          <Text>No other application depends on it.</Text>
        ) : (
          <ul className={styles.list}>
            {application.usedBy.map((a) => (
              <li key={a.id} className={styles.row}>
                <AppLink to={`/applications/${a.id}`}>{a.name}</AppLink>
              </li>
            ))}
          </ul>
        )}
      </Section>

      <FormDialog
        open={adding !== undefined}
        title="Add dependency"
        submitting={add.isPending}
        error={add.error}
        onCancel={() => setAdding(undefined)}
        onSubmit={() => {
          setChecked(true)
          if (adding?.id) add.mutate(adding.id)
        }}
      >
        {adding && (
          <ApplicationPicker
            zoneId={application.zone.id}
            exclude={[application.id, ...application.dependsOn.map((a) => a.id)]}
            value={adding}
            onChange={setAdding}
            validationMessage={checked && !adding.id ? 'Choose an application.' : undefined}
          />
        )}
      </FormDialog>
      <ConfirmDelete
        open={removing !== undefined}
        actionLabel="Remove"
        itemLabel={removing?.name ?? ''}
        description={removing && `${application.name} will no longer be recorded as depending on ${removing.name}.`}
        deleting={remove.isPending}
        error={remove.error}
        onConfirm={() => removing && remove.mutate(removing)}
        onCancel={() => setRemoving(undefined)}
      />
    </>
  )
}
