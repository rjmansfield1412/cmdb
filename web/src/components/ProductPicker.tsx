import { Field, Input, Link, makeStyles, mergeClasses, tokens } from '@fluentui/react-components'
import type { UseQueryResult } from '@tanstack/react-query'
import { useId, useState, type KeyboardEvent } from 'react'
import type { Product } from '../api/types'
import { rankByName } from '../lib/fuzzyRank'

const maxShown = 20

const useStyles = makeStyles({
  wrapper: { position: 'relative' },
  list: {
    listStyle: 'none',
    margin: 0,
    padding: tokens.spacingVerticalXS,
    position: 'absolute',
    insetInline: 0,
    top: '100%',
    zIndex: 1,
    maxHeight: '240px',
    overflowY: 'auto',
    backgroundColor: tokens.colorNeutralBackground1,
    border: `1px solid ${tokens.colorNeutralStroke1}`,
    borderRadius: tokens.borderRadiusMedium,
    boxShadow: tokens.shadow16,
  },
  option: { padding: `${tokens.spacingVerticalXS} ${tokens.spacingHorizontalS}`, borderRadius: tokens.borderRadiusSmall, cursor: 'pointer' },
  active: { backgroundColor: tokens.colorNeutralBackground1Hover },
  addNew: { fontStyle: 'italic' },
})

type Choice = { kind: 'product'; product: Product } | { kind: 'new'; name: string }

/**
 * Picks a catalogue product by typing (an ARIA combobox): names starting with the text first, then names
 * containing it, then close spellings. The last option adds a new product with the typed name.
 */
export function ProductPicker({
  products,
  text,
  onTextChange,
  onPick,
  onAddNew,
  validationMessage,
}: {
  products: UseQueryResult<Product[]>
  text: string
  onTextChange: (text: string) => void
  onPick: (product: Product) => void
  onAddNew: (name: string) => void
  validationMessage?: string
}) {
  const styles = useStyles()
  const listId = useId()
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)

  const typed = text.trim()
  const list = products.data ?? []
  const exact = list.some((p) => p.name.toLocaleLowerCase() === typed.toLocaleLowerCase())
  const choices: Choice[] = [
    ...rankByName(list, text, (p) => p.name)
      .slice(0, maxShown)
      .map((product): Choice => ({ kind: 'product', product })),
    // Offer to add a product only once the catalogue has loaded, or it could add one that already exists.
    ...(typed && !exact && products.isSuccess ? [{ kind: 'new', name: typed } as Choice] : []),
  ]
  const shown = open && choices.length > 0
  const optionId = (index: number) => `${listId}-${index}`

  const choose = (choice: Choice) => {
    setOpen(false)
    if (choice.kind === 'product') onPick(choice.product)
    else onAddNew(choice.name)
  }

  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key === 'ArrowDown') {
      event.preventDefault()
      setOpen(true)
      setActive((i) => Math.min(i + 1, choices.length - 1))
    } else if (event.key === 'ArrowUp') {
      event.preventDefault()
      setActive((i) => Math.max(i - 1, 0))
    } else if (event.key === 'Enter' && shown) {
      event.preventDefault()
      choose(choices[Math.min(active, choices.length - 1)])
    } else if (event.key === 'Escape' && shown) {
      event.stopPropagation()
      setOpen(false)
    }
  }

  return (
    <Field
      label="Product"
      required
      validationState={products.isError || validationMessage ? 'error' : undefined}
      validationMessage={
        products.isError ? (
          <>
            The product list could not be loaded.{' '}
            <Link as="button" inline onClick={() => void products.refetch()}>
              Try again
            </Link>
          </>
        ) : (
          validationMessage
        )
      }
      hint={products.isPending ? 'Loading products…' : 'Type to search; choose “Add product” if it isn\'t in the catalogue yet.'}
    >
      <div className={styles.wrapper}>
        <Input
          role="combobox"
          aria-autocomplete="list"
          aria-expanded={shown}
          aria-controls={listId}
          aria-activedescendant={shown ? optionId(Math.min(active, choices.length - 1)) : undefined}
          autoComplete="off"
          placeholder="Start typing a product name"
          value={text}
          onChange={(_, d) => {
            onTextChange(d.value)
            setActive(0)
            setOpen(true)
          }}
          // Focus starts here when the dialog opens (or after "Pick an existing product instead"): Fluent dialogs
          // leave the page hidden from screen readers if the focused element is removed, so it must always land somewhere.
          autoFocus
          onBlur={() => setOpen(false)}
          onKeyDown={onKeyDown}
        />
        {shown && (
          <ul id={listId} role="listbox" aria-label="Products" className={styles.list}>
            {choices.map((choice, index) => (
              <li
                key={choice.kind === 'product' ? choice.product.id : 'new'}
                id={optionId(index)}
                role="option"
                aria-selected={index === active}
                className={mergeClasses(styles.option, index === active && styles.active, choice.kind === 'new' && styles.addNew)}
                // Keep focus in the box so the list doesn't close before the click lands.
                onMouseDown={(e) => e.preventDefault()}
                onMouseEnter={() => setActive(index)}
                onClick={() => choose(choice)}
              >
                {choice.kind === 'product' ? choice.product.name : `Add product “${choice.name}”`}
              </li>
            ))}
          </ul>
        )}
      </div>
    </Field>
  )
}
