import { Field, Link, Select, type FieldProps } from '@fluentui/react-components'
import type { UseQueryResult } from '@tanstack/react-query'

type Props<T> = {
  label: string
  query: UseQueryResult<readonly T[]>
  value: string
  onChange: (value: string) => void
  /** The first option, such as "Any zone" or "Choose a zone". Leave out when a value is always chosen. */
  emptyOption?: string
  /** Which items to offer; all of them when left out. */
  include?: (item: T) => boolean
  option: (item: T) => { value: string; label: string }
  /** Options to show before the list has loaded, such as the value already saved. */
  fallback?: readonly { value: string; label: string }[]
  required?: boolean
  validationMessage?: string
  hint?: FieldProps['hint']
  className?: string
}

/** A drop-down whose options come from the API, with loading and error states. */
export function QuerySelect<T>({ label, query, value, onChange, emptyOption, include = () => true, option, fallback = [], required, validationMessage, hint, className }: Props<T>) {
  const options = query.data?.filter(include).map(option) ?? fallback
  const error = query.isError ? (
    <>
      The list of options could not be loaded.{' '}
      <Link as="button" inline onClick={() => void query.refetch()}>
        Try again
      </Link>
    </>
  ) : undefined
  return (
    <Field
      label={label}
      required={required}
      className={className}
      hint={hint}
      validationState={error || validationMessage ? 'error' : undefined}
      validationMessage={error ?? validationMessage}
    >
      <Select value={value} disabled={query.isPending && fallback.length === 0} onChange={(_, d) => onChange(d.value)}>
        {query.isPending && fallback.length === 0 ? <option value={value}>Loading…</option> : emptyOption !== undefined && <option value="">{emptyOption}</option>}
        {options.map((o) => (
          <option key={o.value} value={o.value}>
            {o.label}
          </option>
        ))}
      </Select>
    </Field>
  )
}
