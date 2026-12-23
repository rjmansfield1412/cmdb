import { Field, Input, Link, makeStyles, mergeClasses, Portal, tokens, usePositioning } from '@fluentui/react-components'
import { useEffect, useId, useState, type KeyboardEvent } from 'react'

const useStyles = makeStyles({
  list: {
    listStyle: 'none',
    margin: 0,
    padding: tokens.spacingVerticalXS,
    boxSizing: 'border-box',
    maxHeight: '240px',
    overflowY: 'auto',
    backgroundColor: tokens.colorNeutralBackground1,
    border: `1px solid ${tokens.colorNeutralStroke1}`,
    borderRadius: tokens.borderRadiusMedium,
    boxShadow: tokens.shadow16,
  },
  option: {
    padding: `${tokens.spacingVerticalXS} ${tokens.spacingHorizontalS}`,
    borderRadius: tokens.borderRadiusSmall,
    cursor: 'pointer',
    // Only a tint: a list that scrolls under a resting pointer must not move the arrow keys' choice.
    ':hover': { backgroundColor: tokens.colorNeutralBackground1Hover },
  },
  active: { backgroundColor: tokens.colorNeutralBackground1Selected },
  special: { fontStyle: 'italic' },
})

export type ComboChoice = { key: string; label: string; onChoose: () => void; /** Set apart from the found items, such as "Add product". */ special?: boolean }

/** A text box with a list of choices that follows what is typed (an ARIA combobox). The caller finds the choices. */
export function ComboBox({ label, listLabel, required, text, onTextChange, choices, placeholder, hint, loadError, onRetry, validationMessage, autoFocus }: {
  label: string
  listLabel: string
  required?: boolean
  text: string
  onTextChange: (text: string) => void
  choices: ComboChoice[]
  placeholder?: string
  hint?: string
  /** Shown with a Try again link when the choices could not be loaded. */
  loadError?: string
  onRetry: () => void
  validationMessage?: string
  autoFocus?: boolean
}) {
  const styles = useStyles()
  const listId = useId()
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)
  const shown = open && choices.length > 0
  const current = Math.min(active, choices.length - 1)
  const optionId = (index: number) => `${listId}-${index}`
  const { targetRef, containerRef } = usePositioning({ position: 'below', align: 'start', matchTargetSize: 'width' })

  // Follow the arrow keys down a long list. (jsdom has no scrollIntoView.)
  const activeId = shown ? `${listId}-${current}` : undefined
  useEffect(() => {
    if (activeId) document.getElementById(activeId)?.scrollIntoView?.({ block: 'nearest' })
  }, [activeId])

  const choose = (choice: ComboChoice) => {
    setOpen(false)
    choice.onChoose()
  }

  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key === 'ArrowDown') {
      event.preventDefault()
      setOpen(true)
      setActive(Math.min(current + 1, choices.length - 1))
    } else if (event.key === 'ArrowUp') {
      event.preventDefault()
      setActive(Math.max(current - 1, 0))
    } else if (event.key === 'Enter' && shown) {
      event.preventDefault()
      choose(choices[current])
    } else if (event.key === 'Escape' && shown) {
      event.stopPropagation()
      setOpen(false)
    }
  }

  return (
    <Field
      label={label}
      required={required}
      validationState={loadError || validationMessage ? 'error' : undefined}
      validationMessage={
        loadError ? (
          <>
            {loadError}{' '}
            <Link as="button" type="button" inline onClick={onRetry}>
              Try again
            </Link>
          </>
        ) : (
          validationMessage
        )
      }
      hint={hint}
    >
      {/* The label, hint and message belong to the box, not to the list. */}
      {(field) => (
        <>
          <Input
            {...field}
            root={{ ref: targetRef }}
            role="combobox"
            aria-autocomplete="list"
            aria-expanded={shown}
            aria-controls={listId}
            aria-activedescendant={activeId}
            autoComplete="off"
            placeholder={placeholder}
            value={text}
            onChange={(_, d) => {
              onTextChange(d.value)
              setActive(0)
              setOpen(true)
            }}
            autoFocus={autoFocus}
            onClick={() => setOpen(true)}
            onBlur={() => setOpen(false)}
            onKeyDown={onKeyDown}
          />
          {/* In a portal, because a dialog's content clips whatever hangs out of it. */}
          {shown && (
            <Portal>
              <ul ref={containerRef} id={listId} role="listbox" aria-label={listLabel} className={styles.list}>
                {choices.map((choice, index) => (
                  <li
                    key={choice.key}
                    id={optionId(index)}
                    role="option"
                    aria-selected={index === current}
                    className={mergeClasses(styles.option, index === current && styles.active, choice.special && styles.special)}
                    // Keep focus in the box so the list doesn't close before the click lands.
                    onMouseDown={(e) => e.preventDefault()}
                    onClick={() => choose(choice)}
                  >
                    {choice.label}
                  </li>
                ))}
              </ul>
            </Portal>
          )}
        </>
      )}
    </Field>
  )
}
