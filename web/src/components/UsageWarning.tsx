import { Checkbox, Field, MessageBar, MessageBarBody, Spinner, Text } from '@fluentui/react-components'
import type { UseQueryResult } from '@tanstack/react-query'
import type { CatalogUsage } from '../api/types'
import { needsYes, totalUses } from '../lib/usage'
import { counted, joinWords } from '../lib/words'

/**
 * Says what uses a catalogue entry that is being edited, and asks for a yes when the change shows on all of it. If the
 * count can't be loaded it says so, and the edit can still be saved.
 */
export function UsageWarning({ usage, shownChanges, advice, yes, onYes, checked }: {
  usage: UseQueryResult<CatalogUsage>
  /** The name, edition or version is being changed. */
  shownChanges: boolean
  /** What to do instead, if this is probably a mistake. */
  advice?: string
  yes: boolean
  onYes: (yes: boolean) => void
  /** Set once the person has tried to save. */
  checked: boolean
}) {
  const ask = needsYes(usage, shownChanges)
  const uses = usage.data && [
    { count: usage.data.virtualMachines, noun: 'virtual machine' },
    { count: usage.data.applications, noun: 'application' },
  ].filter((u) => u.count > 0)

  return (
    <>
      {usage.isFetching ? (
        <Spinner size="tiny" label="Checking what uses it…" role="status" />
      ) : usage.isError ? (
        <MessageBar intent="warning" role="alert" layout="multiline">
          <MessageBarBody>Could not check what uses it. You can still save; anything that uses it will show your change.</MessageBarBody>
        </MessageBar>
      ) : uses && uses.length > 0 ? (
        <MessageBar intent="warning" role="status" layout="multiline">
          <MessageBarBody>
            {joinWords(uses.map((u) => counted(u.count, u.noun)))} {totalUses(usage.data) === 1 ? 'uses' : 'use'} it and will show your change.
            {advice && ` ${advice}`}
          </MessageBarBody>
        </MessageBar>
      ) : (
        <Text role="status">Nothing uses it yet.</Text>
      )}
      {ask && (
        <Field validationState={checked && !yes ? 'error' : undefined} validationMessage={checked && !yes ? 'Tick this to go ahead.' : undefined}>
          <Checkbox checked={yes} onChange={(_, d) => onYes(d.checked === true)} label="Yes, change it for all of them" />
        </Field>
      )}
    </>
  )
}
