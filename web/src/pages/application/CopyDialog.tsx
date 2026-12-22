import { Button, makeStyles, MessageBar, MessageBarActions, MessageBarBody, MessageBarTitle, Text, tokens } from '@fluentui/react-components'
import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { copyApplication } from '../../api/applications'
import type { Application, CopiedApplication, LeftOut } from '../../api/types'
import { useZones } from '../../app/queries'
import { FormDialog } from '../../components/FormDialog'
import { QuerySelect } from '../../components/QuerySelect'

const useStyles = makeStyles({
  note: { marginBottom: tokens.spacingVerticalM },
  list: { margin: 0, paddingInlineStart: tokens.spacingHorizontalXL },
})

/** Chooses the zone to copy an application to. */
export function CopyDialog({ application, onCopied, onCancel }: {
  application: Application | undefined
  onCopied: (copy: CopiedApplication) => void
  onCancel: () => void
}) {
  const zones = useZones()
  const [zoneId, setZoneId] = useState('')
  const [checked, setChecked] = useState(false)
  const copy = useMutation({ mutationFn: (id: string) => copyApplication(id, zoneId), onSuccess: onCopied })
  return (
    <FormDialog
      open={application !== undefined}
      title={`Copy ${application?.name ?? 'application'} to another zone`}
      submitLabel="Copy"
      submitting={copy.isPending}
      error={copy.error}
      onCancel={() => {
        copy.reset()
        setZoneId('')
        setChecked(false)
        onCancel()
      }}
      onSubmit={() => {
        setChecked(true)
        if (application && zoneId) copy.mutate(application.id)
      }}
    >
      <Text>
        Copies the name, owner, description, components and Internal URLs, and dependencies on applications the other zone also has. VMs and External
        URLs are not copied, because each zone has its own.
      </Text>
      <QuerySelect
        label="Zone"
        required
        query={zones}
        value={zoneId}
        emptyOption="Choose a zone"
        include={(z) => z.id !== application?.zone.id}
        option={(z) => ({ value: z.id, label: z.name })}
        onChange={setZoneId}
        validationMessage={checked && !zoneId ? 'Choose a zone.' : undefined}
      />
    </FormDialog>
  )
}

/** What the copy could not bring along, for the person to add by hand. */
export function LeftOutNote({ leftOut, zoneName, onDismiss }: { leftOut: LeftOut; zoneName: string; onDismiss: () => void }) {
  const styles = useStyles()
  if (leftOut.dependenciesLeftOut.length + leftOut.urlsLeftOut.length === 0) return null
  return (
    <section aria-label="Left out of the copy" className={styles.note}>
      <MessageBar intent="info" layout="multiline">
        <MessageBarBody>
          <MessageBarTitle>Left out of the copy</MessageBarTitle>
          <ul className={styles.list}>
            {leftOut.dependenciesLeftOut.map((name) => (
              <li key={name}>
                Dependency on {name}: {zoneName} has no application with that name.
              </li>
            ))}
            {leftOut.urlsLeftOut.map((u) => (
              <li key={u.url}>
                {u.url} ({u.component}):{' '}
                {u.reason === 'External' ? `External URLs belong to one zone. Add the one for ${zoneName}.` : `already used in ${zoneName}.`}
              </li>
            ))}
          </ul>
        </MessageBarBody>
        <MessageBarActions>
          <Button onClick={onDismiss}>Dismiss</Button>
        </MessageBarActions>
      </MessageBar>
    </section>
  )
}
