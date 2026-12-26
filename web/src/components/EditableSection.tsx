import { Button, makeStyles, tokens } from '@fluentui/react-components'
import { EditRegular } from '@fluentui/react-icons'
import { useState, type FormEvent, type ReactNode } from 'react'
import { ErrorMessage } from './DataState'
import { Section } from './Section'

const useStyles = makeStyles({
  form: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalS },
  actions: { display: 'flex', gap: tokens.spacingHorizontalS },
})

/**
 * One part of a page that is edited and saved on its own. `start` makes the form's starting value from the
 * saved data; `save` sends it and resolves once the API has accepted it. Cancel waits for a save in progress, because
 * the change may already have been made. With `valid`, Save does nothing while it says no, and `form` is told (`checked`)
 * so it can point out what is wrong.
 */
export function EditableSection<T>({
  title,
  view,
  start,
  form,
  valid = () => true,
  save,
}: {
  title: string
  view: ReactNode
  start: () => T
  form: (value: T, setValue: (value: T) => void, checked: boolean) => ReactNode
  valid?: (value: T) => boolean
  save: (value: T) => Promise<unknown>
}) {
  const styles = useStyles()
  const [value, setValue] = useState<T | undefined>()
  const [checked, setChecked] = useState(false)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<unknown>()

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (value === undefined || saving) return
    setChecked(true)
    if (!valid(value)) return
    setSaving(true)
    setError(undefined)
    try {
      await save(value)
      setValue(undefined)
    } catch (caught) {
      setError(caught)
    } finally {
      setSaving(false)
    }
  }

  return (
    <Section
      title={title}
      action={
        value === undefined && (
          <Button size="small" appearance="subtle" icon={<EditRegular />} aria-label={`Edit ${title.toLocaleLowerCase()}`} onClick={() => {
              setChecked(false)
              setValue(start())
            }}>
            Edit
          </Button>
        )
      }
    >
      {value === undefined ? (
        view
      ) : (
        <form className={styles.form} onSubmit={(e) => void submit(e)} noValidate>
          {form(value, setValue, checked)}
          {error !== undefined && <ErrorMessage error={error} title="Not saved" />}
          <div className={styles.actions}>
            <Button type="submit" appearance="primary" size="small" disabledFocusable={saving}>
              {saving ? 'Saving…' : 'Save'}
            </Button>
            <Button
              type="button"
              size="small"
              disabledFocusable={saving}
              onClick={() => {
                setValue(undefined)
                setError(undefined)
              }}
            >
              Cancel
            </Button>
          </div>
        </form>
      )}
    </Section>
  )
}
