import { Button } from '@fluentui/react-components'
import { DeleteRegular, EditRegular } from '@fluentui/react-icons'

/** Edit and Delete buttons for a table row, named after the row's item for screen readers. */
export function RowActions({ label, onEdit, onDelete }: { label: string; onEdit: () => void; onDelete: () => void }) {
  return (
    <>
      <Button size="small" appearance="subtle" icon={<EditRegular />} aria-label={`Edit ${label}`} onClick={onEdit} />
      <Button size="small" appearance="subtle" icon={<DeleteRegular />} aria-label={`Delete ${label}`} onClick={onDelete} />
    </>
  )
}
