import { Button, makeStyles, Subtitle2, tokens } from '@fluentui/react-components'
import { EditRegular } from '@fluentui/react-icons'
import { useId, useState, type FormEvent, type ReactNode } from 'react'
import { ErrorMessage } from './DataState'

const useStyles = makeStyles({
  root: {
    border: `1px solid ${tokens.colorNeutralStroke2}`,
    borderRadius: tokens.borderRadiusMedium,
    padding: tokens.spacingHorizontalM,
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalS,
  },
  heading: { display: 'flex', alignItems: 'center', justifyContent: 'space-between' },
  title: { margin: 0 },
  form: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalS },
  actions: { display: 'flex', gap: tokens.spacingHorizontalS },
})

/** One part of a page that can't be changed, laid out like the ones that can. */
export function ReadOnlySection({ title, children }: { title: string; children: ReactNode }) {
  const styles = useStyles()
  const headingId = useId()
  return (
    <section className={styles.root} aria-labelledby={headingId}>
      <h2 className={styles.title}>
        <Subtitle2 id={headingId}>{title}</Subtitle2>
      </h2>
      {children}
    </section>
  )
}

/**
 * One part of a page that is edited and saved on its own. `start` makes the form's starting value from the
 * saved data; `save` sends it and resolves once the API has accepted it.
 */
export function EditableSection<T>({
  title,
  view,
  start,
  form,
  save,
}: {
  title: string
  view: ReactNode
  start: () => T
  form: (value: T, setValue: (value: T) => void) => ReactNode
  save: (value: T) => Promise<unknown>
}) {
  const styles = useStyles()
  const headingId = useId()
  const [value, setValue] = useState<T | undefined>()
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<unknown>()

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (value === undefined) return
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
    <section className={styles.root} aria-labelledby={headingId}>
      <div className={styles.heading}>
        <h2 className={styles.title}>
          <Subtitle2 id={headingId}>{title}</Subtitle2>
        </h2>
        {value === undefined && (
          <Button size="small" appearance="subtle" icon={<EditRegular />} aria-label={`Edit ${title.toLocaleLowerCase()}`} onClick={() => setValue(start())}>
            Edit
          </Button>
        )}
      </div>
      {value === undefined ? (
        view
      ) : (
        <form className={styles.form} onSubmit={(e) => void submit(e)} noValidate>
          {form(value, setValue)}
          {error !== undefined && <ErrorMessage error={error} title="Not saved" />}
          <div className={styles.actions}>
            <Button type="submit" appearance="primary" size="small" disabledFocusable={saving}>
              {saving ? 'Saving…' : 'Save'}
            </Button>
            <Button
              type="button"
              size="small"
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
    </section>
  )
}
