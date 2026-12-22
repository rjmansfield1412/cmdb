import { useQuery, type QueryKey } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { searchApplications } from '../api/applications'
import { searchVirtualMachines } from '../api/virtualMachines'
import { applicationsKey, vmsKey } from '../app/queries'
import type { Picked } from '../lib/picked'
import { ComboBox } from './ComboBox'

const searchPause = 250
const maxShown = 20

type Item = { id: string; name: string; label: string }

/** `total` counts every match, of which `items` may be only the first page. */
type Found = { items: Item[]; total: number }

type PickerProps = {
  zoneId: string
  /** Ids to leave out, such as those already chosen. */
  exclude: readonly string[]
  value: Picked
  onChange: (value: Picked) => void
  validationMessage?: string
}

function SearchPicker({ label, listLabel, queryKey, search, exclude, value, onChange, validationMessage }: Omit<PickerProps, 'zoneId'> & {
  label: string
  listLabel: string
  queryKey: QueryKey
  search: (q: string, signal: AbortSignal) => Promise<Found>
}) {
  const [q, setQ] = useState(value.text.trim())
  const typed = value.text.trim()
  useEffect(() => {
    const timer = setTimeout(() => setQ(typed), searchPause)
    return () => clearTimeout(timer)
  }, [typed])

  const found = useQuery({ queryKey: [...queryKey, q], queryFn: ({ signal }) => search(q, signal), enabled: !value.id })
  // Until the search has caught up with the typing, the old results could be picked by mistake.
  const current = !value.id && q === typed && found.isSuccess
  const items = current ? found.data.items.filter((item) => !exclude.includes(item.id)) : []

  const hint = !current
    ? 'Searching…'
    : items.length === 0
      ? 'Nothing in this zone matches.'
      : found.data.total > found.data.items.length
        ? `Showing the first ${items.length}. Keep typing to narrow the list.`
        : 'Only this zone is searched.'

  return (
    <ComboBox
      label={label}
      listLabel={listLabel}
      required
      text={value.text}
      onTextChange={(text) => onChange({ text })}
      choices={items.map((item) => ({ key: item.id, label: item.label, onChoose: () => onChange({ text: item.name, id: item.id }) }))}
      placeholder="Start typing a name"
      hint={value.id || found.isError ? undefined : hint}
      loadError={found.isError && !value.id ? 'The list could not be loaded.' : undefined}
      onRetry={() => void found.refetch()}
      validationMessage={validationMessage}
    />
  )
}

// Ask for enough that leaving out the excluded ones still fills the list.
const pageSize = (exclude: readonly string[]) => Math.min(200, maxShown + exclude.length)

/** Finds a VM in one zone as the person types. */
export function VmPicker({ zoneId, ...props }: PickerProps) {
  return (
    <SearchPicker
      {...props}
      label="Virtual machine"
      listLabel="Virtual machines"
      queryKey={[...vmsKey, 'picker', zoneId, pageSize(props.exclude)]}
      search={async (q, signal) => {
        const result = await searchVirtualMachines({ q: q || undefined, zone: zoneId, pageSize: pageSize(props.exclude) }, signal)
        return { total: result.totalCount, items: result.items.map((vm) => ({ id: vm.id, name: vm.name, label: `${vm.name} (${vm.environment})` })) }
      }}
    />
  )
}

/** Finds an application in one zone as the person types. */
export function ApplicationPicker({ zoneId, ...props }: PickerProps) {
  return (
    <SearchPicker
      {...props}
      label="Application"
      listLabel="Applications"
      queryKey={[...applicationsKey, 'picker', zoneId, pageSize(props.exclude)]}
      search={async (q, signal) => {
        const result = await searchApplications({ q: q || undefined, zone: zoneId, pageSize: pageSize(props.exclude) }, signal)
        return { total: result.totalCount, items: result.items.map((a) => ({ id: a.id, name: a.name, label: a.name })) }
      }}
    />
  )
}
