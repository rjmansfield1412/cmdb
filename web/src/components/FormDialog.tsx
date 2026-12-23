import {
  Button,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  makeStyles,
  tokens,
} from '@fluentui/react-components'
import type { FormEvent, ReactNode } from 'react'
import { ErrorMessage } from './DataState'

const useStyles = makeStyles({ fields: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalM } })

/**
 * A dialog holding a form, with Save and Cancel and any error from saving. It can't be closed while saving, or the
 * answer would arrive when another item may be open in it.
 */
export function FormDialog({
  open,
  title,
  submitLabel = 'Save',
  submitting,
  error,
  errorTitle = 'Not saved',
  onSubmit,
  onCancel,
  children,
}: {
  open: boolean
  title: string
  submitLabel?: string
  submitting: boolean
  error: unknown
  errorTitle?: string
  onSubmit: () => void
  onCancel: () => void
  children: ReactNode
}) {
  const styles = useStyles()
  const submit = (event: FormEvent) => {
    event.preventDefault()
    // The Save button still submits while it is only marked as disabled.
    if (submitting) return
    onSubmit()
  }
  return (
    <Dialog open={open} onOpenChange={(_, data) => !data.open && !submitting && onCancel()}>
      <DialogSurface>
        <form onSubmit={submit} noValidate>
          <DialogBody>
            <DialogTitle>{title}</DialogTitle>
            <DialogContent className={styles.fields}>
              {children}
              {error ? <ErrorMessage error={error} title={errorTitle} /> : null}
            </DialogContent>
            <DialogActions>
              {/* Stays focusable while saving, so focus isn't lost (and the page left hidden) when the dialog closes. */}
              <Button type="submit" appearance="primary" disabledFocusable={submitting}>
                {submitting ? 'Saving…' : submitLabel}
              </Button>
              <Button type="button" disabledFocusable={submitting} onClick={onCancel}>
                Cancel
              </Button>
            </DialogActions>
          </DialogBody>
        </form>
      </DialogSurface>
    </Dialog>
  )
}
