import {
  Button,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  Field,
  Input,
  makeStyles,
  Text,
  tokens,
} from '@fluentui/react-components'
import { useState, type ReactNode } from 'react'
import { ApiError } from '../api/client'
import { ErrorMessage } from './DataState'
import { InUseMessage, type InUseFilter } from './InUseMessage'

const useStyles = makeStyles({ content: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalM } })

/**
 * Asks before deleting. With `typeToConfirm`, the Delete button stays disabled until that text (ignoring case)
 * is typed. A 409 answer shows what uses the item when `inUse` says how to find it, and otherwise offers another
 * try: something else changed first. `children` adds to the description, such as what is affected.
 * Like a form dialog, it can't be closed while working.
 */
export function ConfirmDelete({
  open,
  itemLabel,
  actionLabel = 'Delete',
  title = `${actionLabel} ${itemLabel}?`,
  description,
  children,
  typeToConfirm,
  inUse,
  deleting,
  error,
  onConfirm,
  onCancel,
}: {
  open: boolean
  itemLabel: string
  /** The verb on the title and button, such as Uninstall. */
  actionLabel?: string
  title?: string
  description?: string
  children?: ReactNode
  typeToConfirm?: string
  inUse?: InUseFilter
  deleting: boolean
  error: unknown
  onConfirm: () => void
  onCancel: () => void
}) {
  const styles = useStyles()
  const [typed, setTyped] = useState('')
  // The dialog stays mounted between uses; start empty each time it opens.
  if (!open && typed) setTyped('')
  const confirmed = !typeToConfirm || typed.trim().toLocaleLowerCase() === typeToConfirm.toLocaleLowerCase()
  const cancel = () => {
    setTyped('')
    onCancel()
  }
  const conflict = error instanceof ApiError && error.isConflict

  return (
    <Dialog open={open} modalType="alert" onOpenChange={(_, data) => !data.open && !deleting && cancel()}>
      <DialogSurface>
        <DialogBody>
          <DialogTitle>{title}</DialogTitle>
          <DialogContent className={styles.content}>
            <Text>{description ?? 'This cannot be undone.'}</Text>
            {open && children}
            {typeToConfirm && (
              <Field label={`Type ${typeToConfirm} to confirm`}>
                <Input value={typed} onChange={(_, d) => setTyped(d.value)} autoComplete="off" />
              </Field>
            )}
            {conflict && inUse ? (
              <InUseMessage filter={inUse} message={error.message} onLeave={cancel} />
            ) : error ? (
              <ErrorMessage error={error} title="Not done" onRetry={conflict ? onConfirm : undefined} />
            ) : null}
          </DialogContent>
          <DialogActions>
            {/* Stays focusable while working, so focus isn't lost (and the page left hidden) when the dialog closes. */}
            <Button appearance="primary" disabled={!confirmed} disabledFocusable={deleting} onClick={onConfirm}>
              {deleting ? 'Working…' : actionLabel}
            </Button>
            <Button disabledFocusable={deleting} onClick={cancel}>Cancel</Button>
          </DialogActions>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  )
}
