import type { UseQueryResult } from '@tanstack/react-query'
import type { Product } from '../api/types'
import { rankByName } from '../lib/fuzzyRank'
import { ComboBox, type ComboChoice } from './ComboBox'

const maxShown = 20

/**
 * Picks a catalogue product by typing: names starting with the text first, then names containing it, then close
 * spellings. With `onAddNew`, the last choice adds a new product with the typed name.
 */
export function ProductPicker({
  products,
  text,
  onTextChange,
  onPick,
  onAddNew,
  required,
  autoFocus,
  validationMessage,
}: {
  products: UseQueryResult<Product[]>
  text: string
  onTextChange: (text: string) => void
  onPick: (product: Product) => void
  onAddNew?: (name: string) => void
  required?: boolean
  /**
   * Set it when this is the first field of a dialog, or when it replaces the focused element: Fluent dialogs leave
   * the page hidden from screen readers if the focused element is removed, so focus must always land somewhere.
   */
  autoFocus?: boolean
  validationMessage?: string
}) {
  const typed = text.trim()
  const list = products.data ?? []
  const exact = list.some((p) => p.name.toLocaleLowerCase() === typed.toLocaleLowerCase())
  const choices: ComboChoice[] = rankByName(list, text, (p) => p.name)
    .slice(0, maxShown)
    .map((product) => ({ key: product.id, label: product.name, onChoose: () => onPick(product) }))
  // Offer to add a product only once the catalogue has loaded, or it could add one that already exists.
  if (onAddNew && typed && !exact && products.isSuccess) {
    choices.push({ key: 'new', label: `Add product “${typed}”`, special: true, onChoose: () => onAddNew(typed) })
  }

  return (
    <ComboBox
      label="Product"
      listLabel="Products"
      required={required}
      text={text}
      onTextChange={onTextChange}
      choices={choices}
      placeholder="Start typing a product name"
      hint={
        products.isPending
          ? 'Loading products…'
          : onAddNew
            ? 'Type to search; choose “Add product” if it isn\'t in the catalogue yet.'
            : 'Optional. Type to search the catalogue.'
      }
      loadError={products.isError ? 'The product list could not be loaded.' : undefined}
      onRetry={() => void products.refetch()}
      validationMessage={validationMessage}
      autoFocus={autoFocus}
    />
  )
}
