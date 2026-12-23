import { TableHeaderCell } from '@fluentui/react-components'

/** A column heading that sorts by its column, and the other way when it already does. */
export function SortHeaderCell<T extends string>({ label, field, view, onSort }: {
  label: string
  field: T
  view: { sort: T; descending: boolean }
  onSort: (sort: { sort: T; descending: boolean }) => void
}) {
  const active = view.sort === field
  return (
    <TableHeaderCell
      sortDirection={active ? (view.descending ? 'descending' : 'ascending') : undefined}
      onClick={() => onSort({ sort: field, descending: active ? !view.descending : false })}
    >
      {label}
    </TableHeaderCell>
  )
}
