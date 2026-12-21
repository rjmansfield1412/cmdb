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

/** A dialog holding a form, with Save and Cancel and any error from saving. */
export function FormDialog({
  open,
  title,
  submitLabel = 'Save',
  submitting,
  error,
  onSubmit,
  onCancel,
  children,
}: {
  open: boolean
  title: string
  submitLabel?: string
  submitting: boolean
  error: unknown
  onSubmit: () => void
  onCancel: () => void
  children: ReactNode
}) {
  const styles = useStyles()
  const submit = (event: FormEvent) => {
    event.preventDefault()
    onSubmit()
  }
  return (
    <Dialog open={open} onOpenChange={(_, data) => !data.open && onCancel()}>
      <DialogSurface>
        <form onSubmit={submit} noValidate>
          <DialogBody>
            <DialogTitle>{title}</DialogTitle>
            <DialogContent className={styles.fields}>
              {children}
              {error ? <ErrorMessage error={error} title="Not saved" /> : null}
            </DialogContent>
            <DialogActions>
              {/* Stays focusable while saving, so focus isn't lost (and the page left hidden) when the dialog closes. */}
              <Button type="submit" appearance="primary" disabledFocusable={submitting}>
                {submitting ? 'Saving…' : submitLabel}
              </Button>
              <Button type="button" onClick={onCancel}>
                Cancel
              </Button>
            </DialogActions>
          </DialogBody>
        </form>
      </DialogSurface>
    </Dialog>
  )
}
